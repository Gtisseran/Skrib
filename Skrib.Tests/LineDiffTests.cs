using Skrib;

namespace Skrib.Tests;

/// <summary>
/// The comparison shown before a reload: these tests pin which lines are reported as belonging
/// to the editor only (they would be lost) or to the file only (they would arrive), the line
/// numbers that make the rows readable, and the caps that keep a huge document affordable.
/// </summary>
public class LineDiffTests
{
    private static string Kinds(LineDiff.Result diff) =>
        string.Join(",", diff.Rows.Select(r => r.Kind.ToString()));

    [Fact]
    public void Compare_ReportsNoDifferenceForTheSameText()
    {
        var diff = LineDiff.Compare("a\nb\nc", "a\nb\nc");

        Assert.True(diff.IsEmpty);
        Assert.False(diff.Truncated);
        Assert.Equal("Same,Same,Same", Kinds(diff));
    }

    [Fact]
    public void Compare_FlagsALineOnlyTheEditorHas()
    {
        var diff = LineDiff.Compare("a\nb\nc", "a\nc");

        Assert.Equal(1, diff.EditorOnly);
        Assert.Equal(0, diff.DiskOnly);
        var rows = diff.Rows;
        Assert.Equal(new LineDiff.Row(LineDiff.Kind.Same, "a", 1, 1), rows[0]);
        Assert.Equal(new LineDiff.Row(LineDiff.Kind.EditorOnly, "b", 2, 0), rows[1]);
        Assert.Equal(new LineDiff.Row(LineDiff.Kind.Same, "c", 3, 2), rows[2]);
    }

    [Fact]
    public void Compare_FlagsALineOnlyTheFileHas()
    {
        var diff = LineDiff.Compare("a\nc", "a\nb\nc");

        Assert.Equal(0, diff.EditorOnly);
        Assert.Equal(1, diff.DiskOnly);
        Assert.Equal("Same,DiskOnly,Same", Kinds(diff));
        Assert.Equal(new LineDiff.Row(LineDiff.Kind.DiskOnly, "b", 0, 2), diff.Rows[1]);
    }

    [Fact]
    public void Compare_ShowsAChangedLineAsOneLineEachSide()
    {
        var diff = LineDiff.Compare("titre\ntexte à moi\nfin", "titre\ntexte à l'autre\nfin");

        Assert.Equal(1, diff.EditorOnly);
        Assert.Equal(1, diff.DiskOnly);
        Assert.Equal("Same,EditorOnly,DiskOnly,Same", Kinds(diff));
    }

    [Fact]
    public void Compare_IgnoresTheLineEndingConvention()
    {
        // A save from a program using plain newlines changes no line: reporting it as a rewrite
        // of every line would bury the real change.
        var diff = LineDiff.Compare("a\r\nb\r\nc", "a\nb\nc");

        Assert.True(diff.IsEmpty);
        Assert.Equal("Same,Same,Same", Kinds(diff));
    }

    [Fact]
    public void Compare_IgnoresATrailingNewline()
    {
        Assert.True(LineDiff.Compare("a\nb", "a\nb\n").IsEmpty);
        Assert.True(LineDiff.Compare("a\nb", "a\nb\r\n").IsEmpty);
    }

    [Fact]
    public void Compare_HandlesAnEmptySide()
    {
        var added = LineDiff.Compare("", "a\nb");
        Assert.Equal(2, added.DiskOnly);
        Assert.Equal(0, added.EditorOnly);
        Assert.Equal("DiskOnly,DiskOnly", Kinds(added));

        var removed = LineDiff.Compare("a\nb", "");
        Assert.Equal(2, removed.EditorOnly);
        Assert.True(LineDiff.Compare("", "").IsEmpty);
    }

    [Fact]
    public void Compare_CapsTheRowsButKeepsTheCountsExact()
    {
        string editor = string.Join("\n", Enumerable.Range(1, 50).Select(i => "editeur " + i));
        string disk = string.Join("\n", Enumerable.Range(1, 50).Select(i => "disque " + i));

        var diff = LineDiff.Compare(editor, disk, maxRows: 10);

        Assert.True(diff.Truncated);
        Assert.Equal(10, diff.Rows.Count);
        Assert.Equal(50, diff.EditorOnly);
        Assert.Equal(50, diff.DiskOnly);
    }

    /// <summary>
    /// A middle too large to align coherently is still reported honestly: every line of each
    /// side, with the exact counts, rather than a slow alignment nobody would read.
    /// </summary>
    [Fact]
    public void Compare_FallsBackToWholeSidesWhenTheMiddleIsTooLarge()
    {
        string editor = string.Join("\n", Enumerable.Range(1, 1200).Select(i => "editeur " + i));
        string disk = string.Join("\n", Enumerable.Range(1, 1200).Select(i => "disque " + i));

        var diff = LineDiff.Compare(editor, disk, maxRows: 5);

        Assert.True(diff.Truncated);
        Assert.Equal(5, diff.Rows.Count);
        Assert.Equal(1200, diff.EditorOnly);
        Assert.Equal(1200, diff.DiskOnly);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void SplitLines_IsEmptyWithoutText(string? text)
    {
        Assert.Empty(LineDiff.SplitLines(text));
    }

    [Theory]
    [InlineData("a\r\nb", new[] { "a", "b" })]
    [InlineData("a\nb", new[] { "a", "b" })]
    [InlineData("a\rb", new[] { "a", "b" })]
    [InlineData("a\n\nb", new[] { "a", "", "b" })]
    [InlineData("a\n", new[] { "a" })]
    [InlineData("\n", new[] { "" })]
    [InlineData("a", new[] { "a" })]
    public void SplitLines_FollowsTheLineBreaksOfTheDocument(string text, string[] expected)
    {
        Assert.Equal(expected, LineDiff.SplitLines(text));
    }
}
