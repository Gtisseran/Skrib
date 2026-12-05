using Skrib;

namespace Skrib.Tests;

/// <summary>
/// The resumed document is what a plain launch brings back: these tests pin what is worth
/// remembering (a file with its access token), what is not (an untitled document), and the
/// fallback to an empty document on a corrupt or half-written setting.
/// </summary>
public class ResumeSessionTests
{
    private static ResumeSession.Entry Entry(string token = "token", string path = @"C:\notes\a.md") =>
        new(token, path);

    [Fact]
    public void Parse_RoundTripsAnEntry()
    {
        var entry = Entry();

        var parsed = ResumeSession.Parse(ResumeSession.ToJson(entry));

        Assert.Equal(entry, parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"Token\":\"\",\"Path\":\"C:\\\\a.md\"}")]
    [InlineData("{\"Token\":\"token\",\"Path\":\"  \"}")]
    public void Parse_IsNullForMissingCorruptOrHalfWrittenValues(string? json)
    {
        // Startup must fall back to an empty document, never fail on its own setting.
        Assert.Null(ResumeSession.Parse(json));
    }

    [Fact]
    public void IsUsable_NeedsBothTheTokenAndThePath()
    {
        Assert.True(ResumeSession.IsUsable(Entry()));
        Assert.False(ResumeSession.IsUsable(Entry(token: "")));
        Assert.False(ResumeSession.IsUsable(Entry(path: "")));
        Assert.False(ResumeSession.IsUsable(null));
    }

    [Fact]
    public void Next_RemembersTheFileJustOpened()
    {
        var next = ResumeSession.Next(null, "t1", @"C:\notes\b.md");

        Assert.Equal(new ResumeSession.Entry("t1", @"C:\notes\b.md"), next);
    }

    [Fact]
    public void Next_KeepsTheSameEntryInstanceWhenTheFileDidNotChange()
    {
        var current = Entry();

        // No change: the caller can skip writing the setting again.
        Assert.Same(current, ResumeSession.Next(current, current.Token, current.Path));
    }

    [Fact]
    public void Next_ReplacesTheEntryWhenAnotherFileIsOpened()
    {
        var next = ResumeSession.Next(Entry(), "t2", @"C:\notes\b.md");

        Assert.Equal(new ResumeSession.Entry("t2", @"C:\notes\b.md"), next);
    }

    [Fact]
    public void Next_ForgetsTheSessionForAnUntitledDocument()
    {
        // New document, or a document without a file: nothing should be reopened next launch.
        Assert.Null(ResumeSession.Next(Entry(), null, null));
        Assert.Null(ResumeSession.Next(Entry(), "", ""));
        Assert.Null(ResumeSession.Next(Entry(), "t", " "));
        Assert.Null(ResumeSession.Next(null, null, null));
    }

    [Fact]
    public void Parse_RoundTripsTheCaretAndScroll()
    {
        var entry = new ResumeSession.Entry("token", @"C:\notes\a.md", Line: 12, Column: 7, ScrollOffset: 340.5);

        var parsed = ResumeSession.Parse(ResumeSession.ToJson(entry));

        Assert.Equal(entry, parsed);
        Assert.Equal(12, parsed!.Line);
        Assert.Equal(340.5, parsed.ScrollOffset);
    }

    /// <summary>
    /// A session recorded before positions existed holds only the token and the path: it must
    /// still reopen, at the top of the document rather than not at all.
    /// </summary>
    [Fact]
    public void Parse_DefaultsThePositionOfASessionRecordedWithoutOne()
    {
        var parsed = ResumeSession.Parse("{\"Token\":\"token\",\"Path\":\"C:\\\\notes\\\\a.md\"}");

        Assert.NotNull(parsed);
        Assert.Equal(1, parsed!.Line);
        Assert.Equal(1, parsed.Column);
        Assert.Equal(0, parsed.ScrollOffset);
    }

    [Fact]
    public void Next_RecordsThePositionAndReturnsTheSameInstanceWhenNothingMoved()
    {
        var next = ResumeSession.Next(null, "t1", @"C:\notes\b.md", line: 3, column: 9, scrollOffset: 120);
        Assert.Equal(new ResumeSession.Entry("t1", @"C:\notes\b.md", 3, 9, 120), next);

        // Same file, same place: the caller can skip writing the setting again.
        Assert.Same(next, ResumeSession.Next(next, "t1", @"C:\notes\b.md", 3, 9, 120));
        // Same file, caret moved: the entry is rewritten.
        var moved = ResumeSession.Next(next, "t1", @"C:\notes\b.md", 4, 1, 120);
        Assert.NotSame(next, moved);
        Assert.Equal(4, moved!.Line);
    }

    [Fact]
    public void Next_ClampsAnImpossiblePosition()
    {
        var next = ResumeSession.Next(null, "t1", @"C:\notes\b.md", line: 0, column: -5, scrollOffset: double.NaN);

        Assert.Equal(1, next!.Line);
        Assert.Equal(1, next.Column);
        Assert.Equal(0, next.ScrollOffset);
    }

    [Fact]
    public void WithPosition_UpdatesThePositionAndClampsIt()
    {
        var entry = new ResumeSession.Entry("token", @"C:\notes\a.md", 5, 2, 30);

        var moved = ResumeSession.WithPosition(entry, -2, 0, -8);
        Assert.Equal(new ResumeSession.Entry("token", @"C:\notes\a.md", 1, 1, 0), moved);
        Assert.Null(ResumeSession.WithPosition(null, 3, 3, 3));
    }

    [Theory]
    [InlineData("a\r\nb\r\nc", 0, 1, 1)]
    [InlineData("a\r\nb\r\nc", 2, 1, 3)]   // caret inside the \r\n pair, still on line 1
    [InlineData("a\r\nb\r\nc", 3, 2, 1)]
    [InlineData("a\r\nb\r\nc", 4, 2, 2)]
    [InlineData("a\r\nb\r\nc", 6, 3, 1)]
    [InlineData("a\nb\nc", 2, 2, 1)]       // plain newlines
    [InlineData("a\nb\nc", 4, 3, 1)]
    [InlineData("a\rb", 3, 2, 2)]          // a lone carriage return is a line break too
    [InlineData("", 0, 1, 1)]
    [InlineData("abc", 99, 1, 4)]          // clamped to the end of the text
    public void LineColumnAt_FollowsTheLineBreaksOfTheDocument(
        string text, int offset, int expectedLine, int expectedColumn)
    {
        Assert.Equal((expectedLine, expectedColumn), ResumeSession.LineColumnAt(text, offset));
    }

    [Theory]
    [InlineData("a\r\nb\r\nc", 1, 1, 0)]
    [InlineData("a\r\nb\r\nc", 2, 1, 3)]   // start of the second line, after the \r\n pair
    [InlineData("a\r\nb\r\nc", 2, 2, 4)]
    [InlineData("a\r\nb\r\nc", 2, 3, 4)]   // column past the end of its line
    [InlineData("a\r\nb\r\nc", 3, 1, 6)]
    [InlineData("a\nb\nc", 2, 2, 3)]
    [InlineData("a\rb", 2, 2, 3)]
    [InlineData("abc", 1, 9, 3)]
    [InlineData("abc", 9, 1, 3)]            // line past the end of the text
    [InlineData("", 3, 4, 0)]
    public void OffsetFor_ClampsToTheDocument(
        string text, int line, int column, int expectedOffset)
    {
        Assert.Equal(expectedOffset, ResumeSession.OffsetFor(text, line, column));
    }

    /// <summary>
    /// Saving a position then restoring it lands on the same caret, for every offset the user
    /// can actually leave the caret on (a caret cannot sit between the \r and the \n of a
    /// \r\n pair: the editor normalises those breaks).
    /// </summary>
    [Fact]
    public void OffsetFor_RoundTripsWhatLineColumnAtFound()
    {
        const string text = "première ligne\r\nseconde ligne\r\ntroisième";

        foreach (int offset in new[] { 0, 5, 14, 16, 29, 31, text.Length })
        {
            var (line, column) = ResumeSession.LineColumnAt(text, offset);
            Assert.Equal(offset, ResumeSession.OffsetFor(text, line, column));
        }
    }
}
