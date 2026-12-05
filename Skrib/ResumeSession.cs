using System.Text.Json;

namespace Skrib;

/// <summary>
/// The document the next plain launch reopens. It is the file the user was working on, held
/// through a FutureAccessList token (what lets a packaged app read a file picked in an earlier
/// session); the path is kept for display only. Deliberately free of any WinUI dependency so
/// the rules stay verifiable headlessly (same contract as RecentFilesList / WindowPlacement).
/// </summary>
public static class ResumeSession
{
    /// <summary>One document to reopen: FutureAccessList token + display path.</summary>
    public sealed record Entry(string Token, string Path);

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
    /// What the session must remember after a document change: the file just opened or saved,
    /// or null when the document has no file (a new untitled document, a closed one), in which
    /// case nothing should be reopened next time.
    /// </summary>
    public static Entry? Next(Entry? current, string? fileToken, string? filePath)
    {
        if (string.IsNullOrWhiteSpace(fileToken) || string.IsNullOrWhiteSpace(filePath))
        {
            return null;
        }
        if (current is not null && current.Token == fileToken && current.Path == filePath)
        {
            return current;
        }
        return new Entry(fileToken!, filePath!);
    }
}
