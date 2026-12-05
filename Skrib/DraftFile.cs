using System;
using System.IO;

namespace Skrib;

/// <summary>
/// Keeps the text of the current document in a single draft file while it is edited, so work
/// that never reached the disk (an untitled note, or a document closed without saving) is not
/// lost to a crash or a forced close. Only the current document is kept: it is the one the
/// editor shows. Deliberately free of any WinUI dependency so the rules stay verifiable
/// headlessly (same contract as BackupFile / SafeFileWriter).
/// </summary>
public static class DraftFile
{
    /// <summary>File name inside the app's local folder.</summary>
    public const string FileName = "draft.txt";

    /// <summary>Path of the draft inside <paramref name="folder"/>.</summary>
    public static string GetPath(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            throw new ArgumentException("A folder is required.", nameof(folder));
        }
        return Path.Combine(folder, FileName);
    }

    /// <summary>
    /// Replaces the draft with <paramref name="text"/> through <see cref="SafeFileWriter"/>:
    /// the write is atomic, so an interrupted one leaves the previous draft intact.
    /// </summary>
    public static void Write(string folder, string text)
    {
        SafeFileWriter.Write(GetPath(folder), System.Text.Encoding.UTF8.GetBytes(text ?? string.Empty));
    }

    /// <summary>
    /// Draft text, or null when there is none (nothing edited yet, or the last save cleared it).
    /// A draft that cannot be read is reported as absent rather than thrown: restoring it is a
    /// convenience, it must never stop the app from starting.
    /// </summary>
    public static string? Read(string folder)
    {
        try
        {
            string path = GetPath(folder);
            return File.Exists(path) ? File.ReadAllText(path, System.Text.Encoding.UTF8) : null;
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

    /// <summary>Removes the draft; a missing one is not an error.</summary>
    public static void Delete(string folder)
    {
        try
        {
            string path = GetPath(folder);
            if (File.Exists(path)) File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>
    /// True when <paramref name="text"/> is worth keeping as a draft: an empty document has
    /// nothing to recover, and writing it would keep offering an empty draft at startup.
    /// </summary>
    public static bool ShouldKeep(string? text)
    {
        return !string.IsNullOrEmpty(text);
    }

    /// <summary>
    /// True when the editor holds work the draft should record: a modified document that has
    /// no path yet and is not empty. A saved document already has its file (and its .bak), so
    /// writing a draft for it would be a second copy nothing would ever restore.
    /// </summary>
    public static bool ShouldWrite(string? text, bool hasDocumentPath, bool isModified)
    {
        if (hasDocumentPath || !isModified) return false;
        return ShouldKeep(text);
    }

    /// <summary>
    /// Whether a draft found at startup is worth offering: it must hold something, and it
    /// must differ from what the editor already shows (otherwise there is nothing to recover).
    /// </summary>
    public static bool ShouldOffer(string? draft, string? editorText)
    {
        return ShouldKeep(draft) && !string.Equals(draft, editorText, StringComparison.Ordinal);
    }
}
