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
    /// True when the backup was written after the document, i.e. the backup holds work the
    /// document never received, so a launch that opens this document should offer to restore
    /// it. False when the backup is older or as old as the document (the normal case after a
    /// save), where proposing it would go back to a version the document already replaced.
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
