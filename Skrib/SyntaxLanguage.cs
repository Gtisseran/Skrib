using System;
using System.Collections.Generic;

namespace Skrib;

/// <summary>The languages the syntax highlighter knows about. None means plain text.</summary>
public enum SyntaxLanguage
{
    None,
    Json,
    Xml,
    Html,
    Css,
    JavaScript,
    TypeScript,
    CSharp,
    Cpp,
    Python,
    Sql,
    Yaml,
    Markdown,
    Ini,
}

/// <summary>
/// Language detection by file extension and the per-file exclusion list. Deliberately free
/// of any WinUI dependency so the rules stay verifiable headlessly.
/// </summary>
public static class SyntaxLanguages
{
    /// <summary>Languages offered in the manual language list, in display order.</summary>
    public static readonly SyntaxLanguage[] All =
    {
        SyntaxLanguage.Json,
        SyntaxLanguage.Xml,
        SyntaxLanguage.Html,
        SyntaxLanguage.Css,
        SyntaxLanguage.JavaScript,
        SyntaxLanguage.TypeScript,
        SyntaxLanguage.CSharp,
        SyntaxLanguage.Cpp,
        SyntaxLanguage.Python,
        SyntaxLanguage.Sql,
        SyntaxLanguage.Yaml,
        SyntaxLanguage.Markdown,
        SyntaxLanguage.Ini,
    };

    private static readonly Dictionary<string, SyntaxLanguage> ByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".json"] = SyntaxLanguage.Json,
        [".jsonc"] = SyntaxLanguage.Json,
        [".xml"] = SyntaxLanguage.Xml,
        [".xsd"] = SyntaxLanguage.Xml,
        [".xsl"] = SyntaxLanguage.Xml,
        [".xslt"] = SyntaxLanguage.Xml,
        [".svg"] = SyntaxLanguage.Xml,
        [".xaml"] = SyntaxLanguage.Xml,
        [".html"] = SyntaxLanguage.Html,
        [".htm"] = SyntaxLanguage.Html,
        [".xhtml"] = SyntaxLanguage.Html,
        [".css"] = SyntaxLanguage.Css,
        [".js"] = SyntaxLanguage.JavaScript,
        [".mjs"] = SyntaxLanguage.JavaScript,
        [".cjs"] = SyntaxLanguage.JavaScript,
        [".jsx"] = SyntaxLanguage.JavaScript,
        [".ts"] = SyntaxLanguage.TypeScript,
        [".tsx"] = SyntaxLanguage.TypeScript,
        [".mts"] = SyntaxLanguage.TypeScript,
        [".cts"] = SyntaxLanguage.TypeScript,
        [".cs"] = SyntaxLanguage.CSharp,
        [".csx"] = SyntaxLanguage.CSharp,
        [".c"] = SyntaxLanguage.Cpp,
        [".h"] = SyntaxLanguage.Cpp,
        [".cpp"] = SyntaxLanguage.Cpp,
        [".cc"] = SyntaxLanguage.Cpp,
        [".cxx"] = SyntaxLanguage.Cpp,
        [".hpp"] = SyntaxLanguage.Cpp,
        [".hh"] = SyntaxLanguage.Cpp,
        [".hxx"] = SyntaxLanguage.Cpp,
        [".py"] = SyntaxLanguage.Python,
        [".pyw"] = SyntaxLanguage.Python,
        [".sql"] = SyntaxLanguage.Sql,
        [".yml"] = SyntaxLanguage.Yaml,
        [".yaml"] = SyntaxLanguage.Yaml,
        [".md"] = SyntaxLanguage.Markdown,
        [".markdown"] = SyntaxLanguage.Markdown,
        [".ini"] = SyntaxLanguage.Ini,
        [".cfg"] = SyntaxLanguage.Ini,
        [".conf"] = SyntaxLanguage.Ini,
    };

    private static string ExtensionOf(string? path)
    {
        if (string.IsNullOrEmpty(path)) return string.Empty;
        try { return System.IO.Path.GetExtension(path); }
        catch (ArgumentException) { return string.Empty; }
    }

    /// <summary>Detects the language from the file path extension; None when unknown.</summary>
    public static SyntaxLanguage Detect(string? path)
    {
        return ByExtension.TryGetValue(ExtensionOf(path), out var language) ? language : SyntaxLanguage.None;
    }

    /// <summary>Stable settings key of a language ("json", "csharp"...); "none" for None.</summary>
    public static string Key(SyntaxLanguage language)
    {
        return language switch
        {
            SyntaxLanguage.Json => "json",
            SyntaxLanguage.Xml => "xml",
            SyntaxLanguage.Html => "html",
            SyntaxLanguage.Css => "css",
            SyntaxLanguage.JavaScript => "javascript",
            SyntaxLanguage.TypeScript => "typescript",
            SyntaxLanguage.CSharp => "csharp",
            SyntaxLanguage.Cpp => "cpp",
            SyntaxLanguage.Python => "python",
            SyntaxLanguage.Sql => "sql",
            SyntaxLanguage.Yaml => "yaml",
            SyntaxLanguage.Markdown => "markdown",
            SyntaxLanguage.Ini => "ini",
            _ => "none",
        };
    }

    /// <summary>Reads a language key back; unknown keys give None.</summary>
    public static SyntaxLanguage FromKey(string? key)
    {
        foreach (var language in All)
        {
            if (string.Equals(Key(language), key, StringComparison.OrdinalIgnoreCase)) return language;
        }
        return SyntaxLanguage.None;
    }

    /// <summary>UiStrings id of the display name of a language.</summary>
    public static string NameId(SyntaxLanguage language)
    {
        return "syntax.lang." + Key(language);
    }

    /// <summary>The manual choice "no language" (plain text) key.</summary>
    public const string NoneKey = "none";

    /// <summary>
    /// Splits the "ignored extensions" setting into normalized extensions: trimmed, lowercase,
    /// each starting with a dot. Accepts commas, semicolons and spaces as separators.
    /// </summary>
    public static string[] ParseIgnored(string? setting)
    {
        if (string.IsNullOrWhiteSpace(setting)) return Array.Empty<string>();
        var parts = setting.Split(new[] { ',', ';', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var result = new List<string>();
        foreach (var raw in parts)
        {
            string ext = raw.Trim().ToLowerInvariant();
            if (ext.Length == 0) continue;
            if (!ext.StartsWith('.')) ext = "." + ext;
            if (ext.Length > 1 && !result.Contains(ext)) result.Add(ext);
        }
        return result.ToArray();
    }

    /// <summary>True when the file extension is in the user's exclusion list.</summary>
    public static bool IsIgnored(string? path, string? ignoredSetting)
    {
        string ext = ExtensionOf(path).ToLowerInvariant();
        return ext.Length > 0 && Array.IndexOf(ParseIgnored(ignoredSetting), ext) >= 0;
    }
}
