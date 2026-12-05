using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace Skrib;

/// <summary>
/// Hands a file path from a second process to the instance that is already running.
/// A redirected activation carries the platform payload, but a plain command-line launch
/// (execution alias, debugger) keeps its arguments in the launching process only, so the
/// running instance would see nothing. The second process drops the path here just before
/// redirecting and the main instance picks it up from its Activated handler.
/// Deliberately free of any WinUI dependency so the rules stay verifiable headlessly
/// (same contract as CommandLineHelper / SearchHelper).
/// </summary>
public static class LaunchHandoff
{
    /// <summary>
    /// How long a dropped path stays valid. A redirect follows its write immediately, so an
    /// older file is a leftover (the second process died, or was killed by the error dialog)
    /// and must not open a document on an unrelated activation later.
    /// </summary>
    public const int MaxAgeSeconds = 30;

    /// <summary>Machine-wide drop location: the temp folder is writable by both processes.</summary>
    public static string DefaultFilePath => Path.Combine(Path.GetTempPath(), "Skrib.pending-open.txt");

    /// <summary>Writes the path a redirected launch wants the running instance to open.</summary>
    public static void Write(string path, string? filePath = null, DateTimeOffset? now = null)
    {
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            long stamp = (now ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
            File.WriteAllText(filePath ?? DefaultFilePath,
                stamp.ToString(CultureInfo.InvariantCulture) + "\n" + path);
        }
        catch (Exception ex)
        {
            // A missing handoff only costs the extra window the user did not want opened.
            Debug.Write($"Error writing the launch handoff: {ex.Message}");
        }
    }

    /// <summary>
    /// Returns the dropped path and removes the file, or null when there is none, it is
    /// unreadable, or it is stale. The file is consumed either way so a bad entry cannot
    /// fire twice.
    /// </summary>
    public static string? Take(string? filePath = null, DateTimeOffset? now = null)
    {
        string file = filePath ?? DefaultFilePath;
        try
        {
            if (!File.Exists(file)) return null;
            string[] lines = File.ReadAllLines(file);
            File.Delete(file);
            if (lines.Length < 2) return null;
            if (!long.TryParse(lines[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out long stamp))
            {
                return null;
            }

            long age = (now ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds() - stamp;
            if (age < 0 || age > MaxAgeSeconds) return null;

            string path = lines[1].Trim();
            return path.Length > 0 ? path : null;
        }
        catch (Exception ex)
        {
            Debug.Write($"Error reading the launch handoff: {ex.Message}");
            return null;
        }
    }
}
