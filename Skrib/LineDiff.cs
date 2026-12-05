using System;
using System.Collections.Generic;

namespace Skrib;

/// <summary>
/// Line-by-line comparison of the editor's text with the version on disk, so a reload (or a
/// save over another program's work) is a decision the user can take with the differences in
/// front of them instead of a blind choice. Only the changed blocks are shown, each with a few
/// lines of context and a gap over the identical stretches: a change buried in a long file is
/// never pushed out of the list by the unchanged lines above it. Deliberately free of any WinUI
/// dependency so the rule stays verifiable headlessly (same contract as SearchHelper /
/// TextFileCodec).
/// </summary>
public static class LineDiff
{
    /// <summary>Where a line stands relative to the two versions.</summary>
    public enum Kind
    {
        /// <summary>Both versions hold it: shown as context around a change.</summary>
        Same,

        /// <summary>Only the editor holds it: reloading would drop it.</summary>
        EditorOnly,

        /// <summary>Only the file holds it: reloading would bring it.</summary>
        DiskOnly,

        /// <summary>A gap: that many identical lines are not shown. Not a line of the document.</summary>
        Gap,
    }

    /// <summary>
    /// One output line. The line number of the other side is 0 when that side has no such line;
    /// a gap carries no line number and holds its length in <paramref name="HiddenLines"/>.
    /// </summary>
    public sealed record Row(Kind Kind, string Text, int EditorLine, int DiskLine, int HiddenLines = 0);

    /// <summary>
    /// The comparison: the rows to show (capped), whether further changed blocks were left out,
    /// how many blocks were shown out of how many exist, and how many lines belong to each side
    /// only — the counts stay exact even when the rows are capped.
    /// </summary>
    public sealed record Result(
        IReadOnlyList<Row> Rows,
        bool Truncated,
        int DiskOnly,
        int EditorOnly,
        int ShownBlocks,
        int ChangedBlocks)
    {
        /// <summary>True when nothing differs line by line (line endings may still differ).</summary>
        public bool IsEmpty => DiskOnly == 0 && EditorOnly == 0;
    }

    /// <summary>Rows shown at most, gaps included: a comparison is meant to be read.</summary>
    public const int DefaultMaxRows = 400;

    /// <summary>Unchanged lines kept on each side of a changed block.</summary>
    public const int DefaultContextLines = 3;

    // Beyond this many cells the optimal alignment costs more than it is worth: the middle is
    // then shown as "all of yours, then all of theirs", which is still honest, just not minimal.
    private const int MaxAlignmentCells = 1_000_000;

    /// <summary>The alignment as runs of lines, so a long unchanged stretch costs one entry.</summary>
    private readonly record struct Segment(Kind Kind, int Count);

    /// <summary>A stretch of the result: shown lines, or a gap over hidden identical lines.</summary>
    private readonly record struct Piece(Kind Kind, int Count);

    /// <summary>
    /// Compares <paramref name="editorText"/> with <paramref name="diskText"/>. Line breaks are
    /// normalised away ("\r\n", "\n" and "\r" all end a line), so a file whose only change is a
    /// line-ending convention shows no differing line.
    /// </summary>
    public static Result Compare(
        string? editorText,
        string? diskText,
        int maxRows = DefaultMaxRows,
        int context = DefaultContextLines)
    {
        string[] editor = SplitLines(editorText);
        string[] disk = SplitLines(diskText);
        var pieces = BuildPieces(Align(editor, disk), Math.Max(0, context));

        int editorOnly = 0;
        int diskOnly = 0;
        foreach (var piece in pieces)
        {
            if (piece.Kind == Kind.EditorOnly) editorOnly += piece.Count;
            else if (piece.Kind == Kind.DiskOnly) diskOnly += piece.Count;
        }

        var rows = new List<Row>();
        int changedBlocks = 0;
        int shownBlocks = 0;
        int editorLine = 1;
        int diskLine = 1;
        bool inBlock = false;
        bool truncated = false;

        foreach (var piece in pieces)
        {
            if (piece.Kind == Kind.Gap)
            {
                if (rows.Count >= maxRows)
                {
                    truncated = true;
                    break;
                }
                rows.Add(new Row(Kind.Gap, string.Empty, 0, 0, piece.Count));
                // The hidden lines still move the line numbers of what follows.
                editorLine += piece.Count;
                diskLine += piece.Count;
                continue;
            }

            // A block is cut to what is left of the budget rather than dropped entirely.
            int take = Math.Min(piece.Count, maxRows - rows.Count);
            if (take < piece.Count) truncated = true;

            if (piece.Kind == Kind.Same)
            {
                for (int i = 0; i < take; i++)
                {
                    rows.Add(new Row(Kind.Same, editor[editorLine - 1], editorLine, diskLine));
                    editorLine++;
                    diskLine++;
                }
            }
            else
            {
                if (!inBlock)
                {
                    shownBlocks++;
                    inBlock = true;
                }
                for (int i = 0; i < take; i++)
                {
                    if (piece.Kind == Kind.EditorOnly)
                    {
                        rows.Add(new Row(Kind.EditorOnly, editor[editorLine - 1], editorLine, 0));
                        editorLine++;
                    }
                    else
                    {
                        rows.Add(new Row(Kind.DiskOnly, disk[diskLine - 1], 0, diskLine));
                        diskLine++;
                    }
                }
            }

            if (truncated) break;
        }

        // A Same piece between two changes keeps them in one block; a gap ends it. Counting the
        // blocks of the whole comparison keeps the "shown of total" figure exact.
        inBlock = false;
        foreach (var piece in pieces)
        {
            if (piece.Kind == Kind.Gap) { inBlock = false; continue; }
            if (piece.Kind == Kind.Same) continue;
            if (!inBlock) { changedBlocks++; inBlock = true; }
        }

        return new Result(rows, truncated, diskOnly, editorOnly, shownBlocks, changedBlocks);
    }

    /// <summary>
    /// The result as stretches: changed runs kept whole, unchanged runs cut to the context on
    /// either side of a change and replaced by a gap when they are longer than that.
    /// </summary>
    private static List<Piece> BuildPieces(List<Segment> segments, int context)
    {
        var pieces = new List<Piece>();
        for (int i = 0; i < segments.Count; i++)
        {
            var segment = segments[i];
            if (segment.Kind != Kind.Same)
            {
                pieces.Add(new Piece(segment.Kind, segment.Count));
                continue;
            }

            bool previousChanged = i > 0 && segments[i - 1].Kind != Kind.Same;
            bool nextChanged = i + 1 < segments.Count && segments[i + 1].Kind != Kind.Same;
            if (!previousChanged && !nextChanged) continue;

            // The segment's first lines follow the previous change, its last ones precede the
            // next: the context before a change is the end of the segment it sits in.
            int start = previousChanged ? Math.Min(segment.Count, context) : 0;
            int end = nextChanged ? Math.Min(segment.Count, context) : 0;
            if (start + end >= segment.Count)
            {
                pieces.Add(new Piece(Kind.Same, segment.Count));
                continue;
            }
            if (start > 0) pieces.Add(new Piece(Kind.Same, start));
            pieces.Add(new Piece(Kind.Gap, segment.Count - start - end));
            if (end > 0) pieces.Add(new Piece(Kind.Same, end));
        }
        return pieces;
    }

    /// <summary>
    /// Alignment of the two documents as runs. The unchanged head and tail are found first (the
    /// bulk of any real edit), then only the middle is aligned.
    /// </summary>
    private static List<Segment> Align(string[] editor, string[] disk)
    {
        var segments = new List<Segment>();
        void Add(Kind kind, int count)
        {
            if (count <= 0) return;
            if (segments.Count > 0 && segments[^1].Kind == kind)
            {
                segments[^1] = segments[^1] with { Count = segments[^1].Count + count };
            }
            else
            {
                segments.Add(new Segment(kind, count));
            }
        }

        int prefix = 0;
        while (prefix < editor.Length && prefix < disk.Length && editor[prefix] == disk[prefix])
        {
            prefix++;
        }
        int suffix = 0;
        while (suffix < editor.Length - prefix
            && suffix < disk.Length - prefix
            && editor[editor.Length - 1 - suffix] == disk[disk.Length - 1 - suffix])
        {
            suffix++;
        }

        int editorMiddle = editor.Length - prefix - suffix;
        int diskMiddle = disk.Length - prefix - suffix;

        Add(Kind.Same, prefix);
        if ((long)editorMiddle * diskMiddle > MaxAlignmentCells)
        {
            Add(Kind.EditorOnly, editorMiddle);
            Add(Kind.DiskOnly, diskMiddle);
        }
        else
        {
            WalkAlignment(editor, disk, prefix, editorMiddle, diskMiddle, Add);
        }
        Add(Kind.Same, suffix);
        return segments;
    }

    // Longest common subsequence over the changed middle, walked forward into runs.
    private static void WalkAlignment(
        string[] editor, string[] disk, int start, int editorMiddle, int diskMiddle,
        Action<Kind, int> add)
    {
        var lengths = new int[editorMiddle + 1, diskMiddle + 1];
        for (int i = editorMiddle - 1; i >= 0; i--)
        {
            for (int j = diskMiddle - 1; j >= 0; j--)
            {
                lengths[i, j] = editor[start + i] == disk[start + j]
                    ? lengths[i + 1, j + 1] + 1
                    : Math.Max(lengths[i + 1, j], lengths[i, j + 1]);
            }
        }

        int x = 0;
        int y = 0;
        while (x < editorMiddle && y < diskMiddle)
        {
            if (editor[start + x] == disk[start + y])
            {
                add(Kind.Same, 1);
                x++;
                y++;
            }
            else if (lengths[x + 1, y] >= lengths[x, y + 1])
            {
                // The editor's line is the one left out: removing it gets closer to the file.
                add(Kind.EditorOnly, 1);
                x++;
            }
            else
            {
                add(Kind.DiskOnly, 1);
                y++;
            }
        }
        add(Kind.EditorOnly, editorMiddle - x);
        add(Kind.DiskOnly, diskMiddle - y);
    }

    /// <summary>
    /// Lines of <paramref name="text"/> whatever break it uses. A trailing break ends the last
    /// line instead of adding an empty one, so "a\n" and "a" hold the same single line.
    /// </summary>
    public static string[] SplitLines(string? text)
    {
        if (string.IsNullOrEmpty(text)) return Array.Empty<string>();
        var lines = new List<string>();
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\r')
            {
                lines.Add(text.Substring(start, i - start));
                if (i + 1 < text.Length && text[i + 1] == '\n') i++;
                start = i + 1;
            }
            else if (c == '\n')
            {
                lines.Add(text.Substring(start, i - start));
                start = i + 1;
            }
        }
        if (start < text.Length) lines.Add(text.Substring(start));
        return lines.ToArray();
    }
}
