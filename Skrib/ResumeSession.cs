using System;
using System.Text.Json;

namespace Skrib;

/// <summary>
/// The document the next plain launch reopens, and where the caret was in it. The file is held
/// through a FutureAccessList token (what lets a packaged app read a file picked in an earlier
/// session); the path is kept for display only. The position is a line and column plus the
/// editor's vertical scroll, all clamped to the document when restored. Deliberately free of
/// any WinUI dependency so the rules stay verifiable headlessly (same contract as
/// RecentFilesList / WindowPlacement).
/// </summary>
public static class ResumeSession
{
    /// <summary>
    /// One document to reopen: FutureAccessList token, display path, and the caret/scroll the
    /// previous session ended on (1-based, or 1/1/0 for a session saved before positions were
    /// recorded — the JSON defaults keep such an entry readable).
    /// </summary>
    public sealed record Entry(
        string Token,
        string Path,
        int Line = 1,
        int Column = 1,
        double ScrollOffset = 0);

    /// <summary>
    /// Parses the persisted JSON. A missing or corrupt value yields null, so startup simply
    /// opens an empty document instead of failing.
    /// </summary>
    public static Entry? Parse(string? json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            var entry = JsonSerializer.Deserialize<Entry>(json);
            return IsUsable(entry) ? entry : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Serializes for LocalSettings.</summary>
    public static string ToJson(Entry entry)
    {
        return JsonSerializer.Serialize(entry);
    }

    /// <summary>
    /// True when the entry can be reopened: both the token and the path are needed. A path
    /// alone cannot be read again by a packaged app, and a token alone names nothing.
    /// </summary>
    public static bool IsUsable(Entry? entry)
    {
        return entry is not null
            && !string.IsNullOrWhiteSpace(entry.Token)
            && !string.IsNullOrWhiteSpace(entry.Path);
    }

    /// <summary>
    /// What the session must remember after a document change: the file just opened or saved
    /// with the position the editor is at, or null when the document has no file (a new
    /// untitled document, a closed one), in which case nothing should be reopened next time.
    /// The same instance comes back when nothing changed, so the caller can skip the write.
    /// </summary>
    public static Entry? Next(
        Entry? current,
        string? fileToken,
        string? filePath,
        int line = 1,
        int column = 1,
        double scrollOffset = 0)
    {
        if (string.IsNullOrWhiteSpace(fileToken) || string.IsNullOrWhiteSpace(filePath))
        {
            return null;
        }
        var next = new Entry(fileToken!, filePath!, ClampLine(line), ClampColumn(column),
            ClampScroll(scrollOffset));
        return current == next ? current : next;
    }

    /// <summary>The entry with a new caret and scroll position, clamped; null stays null.</summary>
    public static Entry? WithPosition(Entry? entry, int line, int column, double scrollOffset)
    {
        if (entry is null) return null;
        return entry with
        {
            Line = ClampLine(line),
            Column = ClampColumn(column),
            ScrollOffset = ClampScroll(scrollOffset),
        };
    }

    private static int ClampLine(int line) => line < 1 ? 1 : line;

    private static int ClampColumn(int column) => column < 1 ? 1 : column;

    private static double ClampScroll(double offset) =>
        double.IsFinite(offset) && offset > 0 ? offset : 0;

    /// <summary>
    /// Line and column (1-based) of a caret offset. A line ends at "\n", at "\r\n" (counted
    /// once) or at a lone "\r", whichever the document uses: the editor normalises line breaks,
    /// so the rule cannot assume one of them.
    /// </summary>
    public static (int Line, int Column) LineColumnAt(string? text, int offset)
    {
        text ??= string.Empty;
        if (offset < 0) offset = 0;
        if (offset > text.Length) offset = text.Length;

        int line = 1;
        int lineStart = 0;
        for (int i = 0; i < offset; i++)
        {
            char c = text[i];
            bool lineBreak = c == '\n'
                || (c == '\r' && (i + 1 >= text.Length || text[i + 1] != '\n'));
            if (!lineBreak) continue;
            line++;
            lineStart = i + 1;
        }
        return (line, offset - lineStart + 1);
    }

    /// <summary>
    /// Caret offset for a stored line and column, clamped to the document: a line past the end
    /// lands at the end of the text, a column past the end of its line lands at that line's end.
    /// </summary>
    public static int OffsetFor(string? text, int line, int column)
    {
        text ??= string.Empty;
        if (line < 1) line = 1;
        if (column < 1) column = 1;

        int current = 1;
        int i = 0;
        while (current < line && i < text.Length)
        {
            char c = text[i];
            if (c == '\n' || (c == '\r' && (i + 1 >= text.Length || text[i + 1] != '\n')))
            {
                current++;
            }
            i++;
        }
        if (current < line) return text.Length;

        int taken = 0;
        while (taken < column - 1 && i < text.Length && text[i] != '\n' && text[i] != '\r')
        {
            i++;
            taken++;
        }
        return i;
    }
}
