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
}
