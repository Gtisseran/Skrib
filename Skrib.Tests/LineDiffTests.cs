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
        Assert.Equal(0, diff.ChangedBlocks);
        // Nothing changed: there is no block to show, so the dialog just says nothing differs.
        Assert.Empty(diff.Rows);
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
        Assert.Empty(diff.Rows);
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

    private static string Numbered(int count, string prefix = "ligne ") =>
        string.Join("\n", Enumerable.Range(1, count).Select(i => prefix + i));

    /// <summary>
    /// The point of showing blocks instead of the whole document: the leading unchanged lines
    /// must not eat the row budget, so a change 150 lines down still appears with a handful of
    /// rows on screen.
    /// </summary>
    [Fact]
    public void Compare_ShowsAChangeBuriedInALongUnchangedFile()
    {
        string editor = Numbered(300);
        string disk = string.Join("\n", Enumerable.Range(1, 300).Select(i => i == 150 ? "changée ailleurs" : "ligne " + i));

        var diff = LineDiff.Compare(editor, disk, maxRows: 20);

        Assert.False(diff.IsEmpty);
        Assert.False(diff.Truncated);
        Assert.Equal(1, diff.ChangedBlocks);
        Assert.Equal(1, diff.ShownBlocks);
        Assert.Equal(
            new LineDiff.Row(LineDiff.Kind.EditorOnly, "ligne 150", 150, 0),
            diff.Rows.Single(r => r.Kind == LineDiff.Kind.EditorOnly));
        Assert.Equal(
            new LineDiff.Row(LineDiff.Kind.DiskOnly, "changée ailleurs", 0, 150),
            diff.Rows.Single(r => r.Kind == LineDiff.Kind.DiskOnly));
    }

    /// <summary>
    /// The unchanged stretches on both sides of the change are replaced by a gap that says how
    /// many lines it hides, so the counts and the line numbers stay meaningful.
    /// </summary>
    [Fact]
    public void Compare_KeepsContextAroundAChangeAndGapsTheRest()
    {
        string editor = Numbered(300);
        string disk = string.Join("\n", Enumerable.Range(1, 300).Select(i => i == 150 ? "changée" : "ligne " + i));

        var diff = LineDiff.Compare(editor, disk, maxRows: 20, context: 3);

        Assert.Equal(
            new[] { "Gap", "Same", "Same", "Same", "EditorOnly", "DiskOnly", "Same", "Same", "Same", "Gap" },
            diff.Rows.Select(r => r.Kind.ToString()).ToArray());
        // Lines 1..149 are unchanged: 3 of them are kept as context, the other 146 are the gap.
        Assert.Equal(new LineDiff.Row(LineDiff.Kind.Gap, "", 0, 0, 146), diff.Rows[0]);
        // The kept lines are the last three before the change, with their real line numbers.
        Assert.Equal(new LineDiff.Row(LineDiff.Kind.Same, "ligne 147", 147, 147), diff.Rows[1]);
        Assert.Equal(149, diff.Rows[3].EditorLine);
        // Lines 151..300 follow it: 3 kept, 147 hidden.
        Assert.Equal(new LineDiff.Row(LineDiff.Kind.Same, "ligne 151", 151, 151), diff.Rows[6]);
        Assert.Equal(new LineDiff.Row(LineDiff.Kind.Gap, "", 0, 0, 147), diff.Rows[9]);
    }

    /// <summary>
    /// Several distant changes are separate blocks: when the budget runs out, the message can
    /// say how many were shown out of how many, and the first ones are the ones kept.
    /// </summary>
    [Fact]
    public void Compare_CapsWholeBlocksAndSaysHowManyThereAre()
    {
        string editor = Numbered(200);
        string disk = string.Join("\n", Enumerable.Range(1, 200).Select(i =>
            i == 20 || i == 80 || i == 140 || i == 200 ? "changée " + i : "ligne " + i));

        var diff = LineDiff.Compare(editor, disk, maxRows: 8);

        Assert.True(diff.Truncated);
        Assert.Equal(4, diff.ChangedBlocks);
        Assert.Equal(1, diff.ShownBlocks);
        // The first change is on screen: the budget is spent on changes, not on the head.
        Assert.Contains(diff.Rows, r => r.Kind == LineDiff.Kind.EditorOnly && r.Text == "ligne 20");
        Assert.DoesNotContain(diff.Rows, r => r.Text == "ligne 140");
        // The counts stay exact whatever is displayed.
        Assert.Equal(4, diff.EditorOnly);
        Assert.Equal(4, diff.DiskOnly);
    }

    [Fact]
    public void Compare_KeepsShortUnchangedRunsWholeBetweenChanges()
    {
        // Two lines between the changes: with context 3, nothing is hidden and the two changes
        // stay one block, so no gap and no second block.
        var diff = LineDiff.Compare("a\nb\nc\nd", "a\nB\nc\nD", maxRows: 40, context: 3);

        Assert.DoesNotContain(diff.Rows, r => r.Kind == LineDiff.Kind.Gap);
        Assert.Equal(1, diff.ChangedBlocks);
        Assert.Equal(1, diff.ShownBlocks);
    }

    [Fact]
    public void Compare_WithNoRowBudgetStillReportsTheChange()
    {
        var diff = LineDiff.Compare("a\nb", "a\nc", maxRows: 0);

        Assert.Empty(diff.Rows);
        Assert.True(diff.Truncated);
        Assert.Equal(1, diff.EditorOnly);
        Assert.Equal(1, diff.DiskOnly);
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
