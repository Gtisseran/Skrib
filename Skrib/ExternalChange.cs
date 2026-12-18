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

        /// <summary>The file is there but cannot be read (locked, permissions, network): nothing to reload.</summary>
        WarnUnreadable,
    }

    /// <summary>What the disk says about the open file.</summary>
    public enum Presence
    {
        /// <summary>No file at that path.</summary>
        Missing,

        /// <summary>A file is there but this process cannot read it.</summary>
        Unreadable,

        /// <summary>The file is there and readable, with its current timestamp.</summary>
        Present,
    }

    /// <summary>Result of probing the disk: presence and, when present, the write time.</summary>
    public readonly record struct ProbeResult(Presence Kind, DateTime WriteTimeUtc);

    /// <summary>
    /// What the disk says about <paramref name="path"/>. An inaccessible path is not a deleted
    /// one: telling them apart is what keeps the bar from announcing a deletion that never
    /// happened. Existence is answered by the file system first; only when it says there is
    /// nothing is an open attempted, because that call reports an access denial where a plain
    /// existence check just answers false.
    /// </summary>
    public static ProbeResult Probe(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return new ProbeResult(Presence.Missing, default);
        try
        {
            if (File.Exists(path)) return new ProbeResult(Presence.Present, File.GetLastWriteTimeUtc(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new ProbeResult(Presence.Unreadable, default);
        }

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            return new ProbeResult(Presence.Present, File.GetLastWriteTimeUtc(path));
        }
        catch (FileNotFoundException)
        {
            return new ProbeResult(Presence.Missing, default);
        }
        catch (DirectoryNotFoundException)
        {
            return new ProbeResult(Presence.Missing, default);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new ProbeResult(Presence.Unreadable, default);
        }
    }

    /// <summary>
    /// Current write time of <paramref name="path"/>, or null when there is no readable file to
    /// compare (no path, deleted, unreadable). This is both the reference taken at open/save
    /// time and what the periodic check reads back.
    /// </summary>
    public static DateTime? WriteTimeUtc(string? path)
    {
        var probe = Probe(path);
        return probe.Kind == Presence.Present ? probe.WriteTimeUtc : null;
    }

    /// <summary>
    /// Decision for one tick of the periodic check. <paramref name="knownWriteTimeUtc"/> is the
    /// timestamp of the version the editor holds. File systems store timestamps with a coarse
    /// resolution, so a change within that same instant is the editor's own write. A file that
    /// is gone or unreadable is only worth reporting when a version of it was known: an
    /// untitled document, or a file that never had a timestamp here, has nothing to lose.
    /// </summary>
    public static Decision DecideOnDisk(string? path, DateTime? knownWriteTimeUtc, bool isModified)
    {
        if (string.IsNullOrWhiteSpace(path)) return Decision.Ignore;
        var probe = Probe(path);
        if (probe.Kind == Presence.Unreadable)
        {
            return knownWriteTimeUtc is null ? Decision.Ignore : Decision.WarnUnreadable;
        }
        if (probe.Kind == Presence.Missing)
        {
            return knownWriteTimeUtc is null ? Decision.Ignore : Decision.WarnMissing;
        }
        if (knownWriteTimeUtc is not null
            && probe.WriteTimeUtc <= knownWriteTimeUtc.Value.AddMilliseconds(1))
        {
            return Decision.Ignore;
        }
        return isModified ? Decision.Warn : Decision.OfferReload;
    }

    /// <summary>
    /// True when a reloaded text is the same as what the editor already shows: re-reading it
    /// would drop the undo history and the caret position for nothing. Line breaks are
    /// compared as the editor holds them (one CR per break), so a file whose line-ending
    /// convention differs from the TextBox's is still recognised as the same text.
    /// </summary>
    public static bool IsSameText(string? reloaded, string? editorText)
    {
        if (reloaded is null || editorText is null) return string.Equals(reloaded, editorText);
        return string.Equals(
            TextFileCodec.ApplyLineEnding(reloaded, LineEnding.Cr),
            TextFileCodec.ApplyLineEnding(editorText, LineEnding.Cr),
            StringComparison.Ordinal);
    }
}
