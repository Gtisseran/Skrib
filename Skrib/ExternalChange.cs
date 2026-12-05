using System;
using System.IO;

namespace Skrib;

/// <summary>
/// Detects a rewrite of the open file by another program, so the editor can offer to reload
/// the version on disk instead of overwriting it at the next save. The window compares the
/// file's timestamp on a timer; this class holds the whole rule: what counts as a change, and
/// what the editor should do about it. Deliberately free of any WinUI dependency so the rule
/// stays verifiable headlessly (same contract as BackupFile / TextFileCodec).
/// </summary>
public static class ExternalChange
{
    /// <summary>
    /// What the editor should do about the open file.
    /// </summary>
    public enum Decision
    {
        /// <summary>Nothing to do: no file, no change, or the file is gone.</summary>
        Ignore,

        /// <summary>The file was rewritten and the editor can re-read it in place (not modified).</summary>
        OfferReload,

        /// <summary>The file changed while the document has unsaved edits: reloading would lose them.</summary>
        Warn,
    }

    /// <summary>
    /// Current write time of <paramref name="path"/>, or null when there is no file to compare
    /// (no path, deleted, unreadable). This is both the reference taken at open/save time and
    /// what the periodic check reads back.
    /// </summary>
    public static DateTime? WriteTimeUtc(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether <paramref name="path"/> changed after <paramref name="knownWriteTimeUtc"/>, the
    /// timestamp of the version the editor holds. File systems store timestamps with a coarse
    /// resolution, so a change within that same instant is the editor's own write; a file that
    /// is gone is not a change to reload.
    /// </summary>
    public static bool IsNewerThanKnown(string? path, DateTime? knownWriteTimeUtc)
    {
        var last = WriteTimeUtc(path);
        return last is not null && (knownWriteTimeUtc is null || last.Value > knownWriteTimeUtc.Value.AddMilliseconds(1));
    }

    /// <summary>
    /// Action for a change: an unsaved document must be told, a saved one only asked to reload.
    /// <paramref name="documentPath"/> is null for an untitled document.
    /// </summary>
    public static Decision Decide(string? documentPath, bool changed, bool isModified)
    {
        if (!changed || string.IsNullOrWhiteSpace(documentPath)) return Decision.Ignore;
        return isModified ? Decision.Warn : Decision.OfferReload;
    }

    /// <summary>
    /// True when a reloaded text is the same as what the editor already shows: re-reading it
    /// would drop the undo history and the caret position for nothing.
    /// </summary>
    public static bool IsSameText(string? reloaded, string? editorText)
    {
        return string.Equals(reloaded, editorText, StringComparison.Ordinal);
    }
}
