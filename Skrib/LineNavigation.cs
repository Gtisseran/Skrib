using System;
using System.Collections.Generic;

namespace Skrib;

/// <summary>
/// Line-number navigation (Aller à la ligne / Go to line) over the line starts the caret
/// info already caches. Deliberately free of any WinUI dependency so the rule stays
/// verifiable headlessly (same contract as SearchHelper / TextFileCodec).
/// </summary>
public static class LineNavigation
{
    /// <summary>
    /// Offsets of every line start in <paramref name="text"/>, the first one being 0. A line
    /// ends at LF, at CRLF (counted once) or at a lone CR, whichever the text uses: the editor
    /// normalises line breaks to CR, while a file read from disk can still hold CRLF or LF.
    /// </summary>
    public static List<int> GetLineStarts(string? text)
    {
        var starts = new List<int> { 0 };
        text ??= string.Empty;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            bool lineBreak = c == '\n'
                || (c == '\r' && (i + 1 >= text.Length || text[i + 1] != '\n'));
            if (lineBreak) starts.Add(i + 1);
        }
        return starts;
    }

    /// <summary>
    /// Caret offset at the start of <paramref name="lineNumber"/> (1-based). A line outside
    /// the document, or an empty start list, gives -1 instead of a guess: the caller keeps
    /// the caret where it is. <paramref name="lineStarts"/> must hold the offset of every
    /// line start, the first one being 0.
    /// </summary>
    public static int GetLineStart(IReadOnlyList<int>? lineStarts, int lineNumber)
    {
        if (lineStarts is null || lineStarts.Count == 0) return -1;
        if (lineNumber < 1 || lineNumber > lineStarts.Count) return -1;
        // The cached list drives the status bar as well: a value out of the document means
        // the cache is stale, and guessing from it would move the caret to the wrong place.
        int start = lineStarts[lineNumber - 1];
        return start < 0 ? -1 : start;
    }

    /// <summary>
    /// Line number (1-based) the caret sits on, for the text of the prompt. A position
    /// outside the document is clamped to its bounds.
    /// </summary>
    public static int GetLineNumber(IReadOnlyList<int>? lineStarts, int caretPosition)
    {
        if (lineStarts is null || lineStarts.Count == 0) return 1;
        if (caretPosition < 0) caretPosition = 0;

        // Binary search: the greatest line start at or before the caret.
        int lo = 0;
        int hi = lineStarts.Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (lineStarts[mid] <= caretPosition) lo = mid;
            else hi = mid - 1;
        }
        return lo + 1;
    }

    /// <summary>
    /// Line number typed in the prompt, or -1 when it is not a positive integer. The
    /// parsing is tolerant of the spaces a paste can bring in (" 12 "), nothing more.
    /// </summary>
    public static int ParseLineNumber(string? input)
    {
        if (input is null) return -1;
        if (!int.TryParse(input.Trim(), System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out int line))
        {
            return -1;
        }
        // NumberStyles.None accepts "0": a line number starts at 1.
        return line >= 1 ? line : -1;
    }
}
