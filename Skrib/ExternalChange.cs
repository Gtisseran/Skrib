using System;
using System.IO;

namespace Skrib;

/// <summary>
/// Detects a rewrite, a deletion or a rename of the open file by another program, so the editor
/// can offer to reload (or to save elsewhere) instead of silently overwriting that work at the
/// next save. The window compares the file's timestamp on a timer; this class holds the whole
/// rule: what counts as a change, and what the editor should do about it. Deliberately free of
/// any WinUI dependency so the rule stays verifiable headlessly (same contract as
/// BackupFile / TextFileCodec).
/// </summary>
public static class ExternalChange
{
    /// <summary>
    /// What the editor should do about the open file.
    /// </summary>
    public enum Decision
    {
        /// <summary>Nothing to do: no file, no change, or nothing known to lose.</summary>
        Ignore,

        /// <summary>The file was rewritten and the editor can re-read it in place (not modified).</summary>
        OfferReload,

        /// <summary>The file changed while the document has unsaved edits: reloading would lose them.</summary>
        Warn,

        /// <summary>The file is gone (deleted or renamed): saving would recreate it, so save elsewhere.</summary>
        WarnMissing,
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
    /// Decision for one tick of the periodic check. <paramref name="knownWriteTimeUtc"/> is the
    /// timestamp of the version the editor holds. File systems store timestamps with a coarse
    /// resolution, so a change within that same instant is the editor's own write. A file that
    /// is gone is only worth reporting when a version of it was known: an untitled document, or
    /// a file that never had a timestamp here, has nothing to lose.
    /// </summary>
    public static Decision DecideOnDisk(string? path, DateTime? knownWriteTimeUtc, bool isModified)
    {
        if (string.IsNullOrWhiteSpace(path)) return Decision.Ignore;
        var last = WriteTimeUtc(path);
        if (last is null)
        {
            return knownWriteTimeUtc is null ? Decision.Ignore : Decision.WarnMissing;
        }
        if (knownWriteTimeUtc is not null
            && last.Value <= knownWriteTimeUtc.Value.AddMilliseconds(1))
        {
            return Decision.Ignore;
        }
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
