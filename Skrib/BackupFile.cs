using System;
using System.Globalization;
using System.IO;

namespace Skrib;

/// <summary>
/// Locates the ".bak" copy that <see cref="SafeFileWriter"/> keeps next to a document, so the
/// save side and the restore side cannot drift apart. Deliberately free of any WinUI
/// dependency, like TextFileCodec / SafeFileWriter, so the rule stays testable headlessly.
/// </summary>
public static class BackupFile
{
    /// <summary>Suffix appended to the document name. Owned here, reused by the writer.</summary>
    public const string Extension = ".bak";

    /// <summary>
    /// Path of the backup belonging to <paramref name="documentPath"/>, in the same folder.
    /// A document without a path has no backup, so this throws rather than inventing one.
    /// </summary>
    public static string GetPath(string documentPath)
    {
        if (string.IsNullOrWhiteSpace(documentPath))
        {
            throw new ArgumentException("A document path is required.", nameof(documentPath));
        }
        return documentPath + Extension;
    }

    /// <summary>
    /// True when the document has a backup to restore. An unsaved document (no path) never
    /// has one, which is why a missing path is answered here instead of thrown.
    /// </summary>
    public static bool Exists(string? documentPath)
    {
        if (string.IsNullOrWhiteSpace(documentPath))
        {
            return false;
        }
        return File.Exists(documentPath + Extension);
    }

    /// <summary>
    /// True when the backup was written after the document, i.e. the document holds newer
    /// work than the backup ever saw, so offering the backup at startup would propose going
    /// back to an older version and the prompt is pointless.
    /// </summary>
    public static bool IsNewerThanDocument(string? documentPath)
    {
        if (!Exists(documentPath))
        {
            return false;
        }
        try
        {
            if (!File.Exists(documentPath))
            {
                return false;
            }
            return File.GetLastWriteTimeUtc(documentPath + Extension) > File.GetLastWriteTimeUtc(documentPath);
        }
        catch (IOException)
        {
            // A timestamp that cannot be read is no reason to prompt.
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// The command-line argument that opens a document and asks whether to restore it from an
    /// older backup. Opening a backup directly is not allowed (the restore reads it as the
    /// backup of the document it names), hence the explicit flag. Without the matching path,
    /// "--offer-backup" is an ordinary argument nothing acts on.
    /// </summary>
    public const string OfferRestoreFlag = "--offer-backup";

    /// <summary>True when <paramref name="args"/> asks for the startup restore prompt.</summary>
    public static bool WantsOffer(string[]? args)
    {
        if (args is null) return false;
        foreach (string arg in args)
        {
            if (string.Equals(arg, OfferRestoreFlag, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Phrase naming the backup in the startup prompt: its timestamp in the user's own
    /// format, so "recent" is judged against something concrete rather than trusted.
    /// </summary>
    public static string Describe(string? documentPath, DateTime localTime, CultureInfo culture)
    {
        string stamp = localTime.ToString("g", culture);
        if (string.IsNullOrWhiteSpace(documentPath))
        {
            return stamp;
        }
        return Path.GetFileName(documentPath + Extension) + " - " + stamp;
    }
}
