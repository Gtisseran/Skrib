using System;
using System.Collections.Concurrent;
using System.IO;

namespace Skrib;

/// <summary>
/// Writes a document to disk so an interrupted save cannot truncate it: the bytes go to a
/// temporary file in the target directory, are flushed to the disk, and only then replace
/// the destination in one rename. The previous version is kept as a ".bak" file.
/// Deliberately free of any WinUI dependency so the rules stay verifiable headlessly
/// (same contract as TextFileCodec / CommandLineHelper).
/// </summary>
public static class SafeFileWriter
{
    /// <summary>Suffix of the backup holding the version replaced by the last save.</summary>
    public const string BackupExtension = BackupFile.Extension;

    /// <summary>Suffix of the temporary file written before the atomic replace.</summary>
    public const string TempSuffix = ".skrib-save.tmp";
    private static readonly ConcurrentDictionary<string, object> PathLocks = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Replaces <paramref name="path"/> with <paramref name="content"/>, keeping the
    /// previous version in <paramref name="path"/> + ".bak". A new file gets no backup.
    /// </summary>
    public static void Write(string path, byte[] content)
    {
        if (string.IsNullOrEmpty(path)) throw new ArgumentException("A target path is required.", nameof(path));
        content ??= Array.Empty<byte>();

        string lockKey = Path.GetFullPath(path);
        lock (PathLocks.GetOrAdd(lockKey, static _ => new object()))
        {
            string tempPath = path + "." + Guid.NewGuid().ToString("N") + TempSuffix;
            try
            {
                // Flush to the physical disk before the rename: a power cut after the rename
                // must not leave the destination pointing at bytes that were never written.
                using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(content, 0, content.Length);
                    stream.Flush(flushToDisk: true);
                }

                if (File.Exists(path))
                {
                    // The backup is deliberately not deleted first: if the replace fails, the
                    // version saved before it must still be there. ReplaceFile overwrites an
                    // existing backup itself, in the same operation that swaps the document.
                    // Same directory as the destination, so the replace stays a single rename.
                    File.Replace(tempPath, path, BackupFile.GetPath(path), ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(tempPath, path);
                }
            }
            finally
            {
                // Only reached while the temporary copy still exists (a failed save): the
                // destination itself was never touched.
                try
                {
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }
}
