using System;
using System.Collections.Generic;

namespace Skrib;

/// <summary>
/// Line-by-line comparison of the editor's text with the version on disk, so a reload (or a
/// save over another program's work) is a decision the user can take with the differences in
/// front of them instead of a blind choice. Deliberately free of any WinUI dependency so the
/// rule stays verifiable headlessly (same contract as SearchHelper / TextFileCodec).
/// </summary>
public static class LineDiff
{
    /// <summary>Where a line stands relative to the two versions.</summary>
    public enum Kind
    {
        /// <summary>Both versions hold it.</summary>
        Same,

        /// <summary>Only the editor holds it: reloading would drop it.</summary>
        EditorOnly,

        /// <summary>Only the file holds it: reloading would bring it.</summary>
        DiskOnly,
    }

    /// <summary>
    /// One output line. The line number of the other side is 0 when that side has no such line.
    /// </summary>
    public sealed record Row(Kind Kind, string Text, int EditorLine, int DiskLine);

    /// <summary>
    /// The comparison: the rows to show (capped), whether the list was cut, and how many lines
    /// belong to each side only — the counts stay exact even when the rows are capped.
    /// </summary>
    public sealed record Result(IReadOnlyList<Row> Rows, bool Truncated, int DiskOnly, int EditorOnly)
    {
        /// <summary>True when nothing differs line by line (line endings may still differ).</summary>
        public bool IsEmpty => DiskOnly == 0 && EditorOnly == 0;
    }

    /// <summary>Rows shown at most: a comparison is meant to be read, not scrolled forever.</summary>
    public const int DefaultMaxRows = 400;

    // Beyond this many cells the optimal alignment costs more than it is worth: the middle is
    // then shown as "all of yours, then all of theirs", which is still honest, just not minimal.
    private const int MaxAlignmentCells = 1_000_000;

    /// <summary>
    /// Compares <paramref name="editorText"/> with <paramref name="diskText"/>. Line breaks are
    /// normalised away ("\r\n", "\n" and "\r" all end a line), so a file whose only change is a
    /// line-ending convention shows no differing line.
    /// </summary>
    public static Result Compare(string? editorText, string? diskText, int maxRows = DefaultMaxRows)
    {
        string[] editor = SplitLines(editorText);
        string[] disk = SplitLines(diskText);
        var rows = new List<Row>();
        bool truncated = false;
        int diskOnly = 0;
        int editorOnly = 0;

        void Emit(Kind kind, string text, int editorLine, int diskLine)
        {
            if (kind == Kind.DiskOnly) diskOnly++;
            else if (kind == Kind.EditorOnly) editorOnly++;
            if (rows.Count >= maxRows)
            {
                truncated = true;
                return;
            }
            rows.Add(new Row(kind, text, editorLine, diskLine));
        }

        // The unchanged head and tail are the bulk of any real edit: finding them first keeps
        // the alignment below small.
        int prefix = 0;
        while (prefix < editor.Length && prefix < disk.Length && editor[prefix] == disk[prefix])
        {
            Emit(Kind.Same, editor[prefix], prefix + 1, prefix + 1);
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
        if ((long)editorMiddle * diskMiddle > MaxAlignmentCells)
        {
            for (int i = 0; i < editorMiddle; i++)
            {
                Emit(Kind.EditorOnly, editor[prefix + i], prefix + i + 1, 0);
            }
            for (int j = 0; j < diskMiddle; j++)
            {
                Emit(Kind.DiskOnly, disk[prefix + j], 0, prefix + j + 1);
            }
        }
        else
        {
            EmitAligned(editor, disk, prefix, editorMiddle, diskMiddle, Emit);
        }

        for (int i = 0; i < suffix; i++)
        {
            int editorLine = editor.Length - suffix + i + 1;
            int diskLine = disk.Length - suffix + i + 1;
            Emit(Kind.Same, editor[editorLine - 1], editorLine, diskLine);
        }

        return new Result(rows, truncated, diskOnly, editorOnly);
    }

    // Longest common subsequence over the changed middle, walked forward to emit the rows.
    private static void EmitAligned(
        string[] editor, string[] disk, int start, int editorMiddle, int diskMiddle,
        Action<Kind, string, int, int> emit)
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
                emit(Kind.Same, editor[start + x], start + x + 1, start + y + 1);
                x++;
                y++;
            }
            else if (lengths[x + 1, y] >= lengths[x, y + 1])
            {
                // The editor's line is the one left out: removing it gets closer to the file.
                emit(Kind.EditorOnly, editor[start + x], start + x + 1, 0);
                x++;
            }
            else
            {
                emit(Kind.DiskOnly, disk[start + y], 0, start + y + 1);
                y++;
            }
        }
        for (; x < editorMiddle; x++) emit(Kind.EditorOnly, editor[start + x], start + x + 1, 0);
        for (; y < diskMiddle; y++) emit(Kind.DiskOnly, disk[start + y], 0, start + y + 1);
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
