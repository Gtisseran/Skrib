using System;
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
}
