using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Skrib;

/// <summary>
/// Command-line parsing for "Skrib.exe notes.md" and for shortcuts carrying a file path.
/// Only the documents the editor can open are accepted (see SupportedExtensions), and
/// options are ignored, so an accidental flag never becomes a file name.
/// Deliberately free of any WinUI dependency so the rules stay verifiable headlessly
/// (same contract as SearchHelper / RecentFilesList / TextFileCodec).
/// </summary>
public static class CommandLineHelper
{
    /// <summary>
    /// File extensions the app opens: plain-text formats only. Keep in sync with the
    /// file type associations in Package.appxmanifest.
    /// </summary>
    public static readonly IReadOnlyList<string> SupportedExtensions = new[]
    {
        ".txt", ".md", ".markdown", ".mdown",
        ".log", ".csv", ".tsv", ".json", ".xml",
        ".yaml", ".yml", ".ini", ".cfg", ".conf", ".toml",
        ".html", ".htm", ".css", ".js", ".ts", ".jsx", ".tsx",
        ".py", ".cs", ".c", ".h", ".cpp", ".hpp", ".java", ".sql",
        ".sh", ".ps1", ".srt",
    };

    /// <summary>Markdown extensions that get the rendered preview and share one save choice.</summary>
    public static readonly IReadOnlyList<string> MarkdownExtensions = new[] { ".md", ".markdown", ".mdown" };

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

    /// <summary>True for a path with a supported plain-text extension, any case.</summary>
    public static bool IsSupportedPath(string? path)
    {
        return IsSupportedExtension(Path.GetExtension(path ?? string.Empty));
    }

    /// <summary>True for a path with a Markdown extension (.md / .markdown / .mdown, any case).</summary>
    public static bool IsMarkdownPath(string? path)
    {
        return IsMarkdownExtension(Path.GetExtension(path ?? string.Empty));
    }

    /// <summary>True for an extension from SupportedExtensions (with the leading dot, any case).</summary>
    public static bool IsSupportedExtension(string? extension)
    {
        return MatchesExtension(extension, SupportedExtensions);
    }

    /// <summary>True for an extension from MarkdownExtensions (with the leading dot, any case).</summary>
    public static bool IsMarkdownExtension(string? extension)
    {
        return MatchesExtension(extension, MarkdownExtensions);
    }

    private static bool MatchesExtension(string? extension, IReadOnlyList<string> extensions)
    {
        if (string.IsNullOrWhiteSpace(extension)) return false;
        foreach (var supported in extensions)
        {
            if (string.Equals(supported, extension, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}
