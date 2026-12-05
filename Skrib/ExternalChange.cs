using System;
using System.IO;

namespace Skrib;

/// <summary>
/// Decides what an outside edit to the open document means for the editor. A file changed by
/// another program is work the document does not hold; reloading it without asking would
/// throw away the editor's copy, and skipping it would let the next save overwrite that work.
/// The window compares the file's timestamp on a timer and asks this class what to do.
/// Deliberately free of any WinUI dependency so the rule stays verifiable headlessly (same
/// contract as BackupFile / TextFileCodec).
/// </summary>
public static class ExternalChange
{
    /// <summary>
    /// What the editor should do about a change notification for the open file.
    /// </summary>
    public enum Decision
    {
        /// <summary>Nothing to do: no file, no pending change, or the file is gone.</summary>
        Ignore,

        /// <summary>The file was rewritten and the editor can re-read it in place (not modified).</summary>
        OfferReload,

        /// <summary>The file changed while the document has unsaved edits: reloading would lose them.</summary>
        Warn,
    }

    /// <summary>
    /// Whether <paramref name="path"/> changed after <paramref name="knownWriteTimeUtc"/>, the
    /// timestamp of the version the editor holds. A file that is gone (deleted or renamed by
    /// the other program) or a timestamp that cannot be read is not a change to reload.
    /// </summary>
    public static bool IsNewerThanKnown(string? path, DateTime? knownWriteTimeUtc)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            if (!File.Exists(path)) return false;
            var last = File.GetLastWriteTimeUtc(path);
            // File systems store timestamps with a coarse resolution: a change within the
            // save's own second is the editor's write, not a later one.
            return knownWriteTimeUtc is null || last > knownWriteTimeUtc.Value.AddMilliseconds(1);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Action for a change notification: an unsaved document must be told, a saved one only
    /// asked to reload. <paramref name="documentPath"/> is null for an untitled document.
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
