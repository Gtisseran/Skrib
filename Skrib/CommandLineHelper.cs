using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Skrib;

/// <summary>
/// Command-line parsing for "Skrib.exe notes.md" and for shortcuts carrying a file path.
/// Only the documents the editor can open are accepted (.txt / .md), and options are
/// ignored, so an accidental flag never becomes a file name.
/// Deliberately free of any WinUI dependency so the rules stay verifiable headlessly
/// (same contract as SearchHelper / RecentFilesList / TextFileCodec).
/// </summary>
public static class CommandLineHelper
{
    /// <summary>File extensions the app opens from the command line.</summary>
    private static readonly string[] SupportedExtensions = { ".txt", ".md" };

    /// <summary>
    /// Splits a raw Windows command line into arguments, honouring double quotes so a path
    /// with spaces stays one argument. Quotes are removed from the result.
    /// </summary>
    public static List<string> Split(string? commandLine)
    {
        var arguments = new List<string>();
        if (string.IsNullOrWhiteSpace(commandLine)) return arguments;

        var current = new StringBuilder();
        bool inQuotes = false;
        foreach (char c in commandLine)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }
            if (!inQuotes && char.IsWhiteSpace(c))
            {
                if (current.Length > 0)
                {
                    arguments.Add(current.ToString());
                    current.Clear();
                }
                continue;
            }
            current.Append(c);
        }
        if (current.Length > 0) arguments.Add(current.ToString());
        return arguments;
    }

    /// <summary>
    /// First argument naming a supported text file, or null. Options ("-…" / "/…") and
    /// unsupported extensions are skipped. Arguments are expected already split, as
    /// <see cref="Split"/> and Environment.GetCommandLineArgs both return them.
    /// </summary>
    public static string? FindFilePath(IEnumerable<string>? arguments)
    {
        if (arguments is null) return null;
        foreach (var argument in arguments)
        {
            if (string.IsNullOrEmpty(argument)) continue;
            if (argument[0] == '-' || argument[0] == '/') continue;
            if (IsSupportedPath(argument)) return argument;
        }
        return null;
    }

    /// <summary>
    /// Resolves a relative path against the current working directory. Needed because the
    /// working directory belongs to the process that was launched: a redirected activation
    /// only carries the string, so "notes.md" must be made absolute before it is forwarded.
    /// Returns null for an unusable path.
    /// </summary>
    public static string? ToAbsolutePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>True for a path with a supported text extension (.txt / .md, any case).</summary>
    public static bool IsSupportedPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        string extension = Path.GetExtension(path);
        foreach (var supported in SupportedExtensions)
        {
            if (string.Equals(supported, extension, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}
