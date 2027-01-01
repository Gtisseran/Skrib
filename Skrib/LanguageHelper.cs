using System;

namespace Skrib;

/// <summary>
/// Language tags and resolution rules shared by the UI and the tests.
/// Deliberately free of any WinUI dependency so the rules stay verifiable headlessly.
/// </summary>
public static class LanguageHelper
{
    /// <summary>Pseudo-tag meaning "follow the OS display language".</summary>
    public const string SystemTag = "System";

    public const string English = "en";
    public const string French = "fr";
    public const string Spanish = "es";
    public const string German = "de";
    public const string Portuguese = "pt";
    public const string Japanese = "ja";
    public const string Korean = "ko";
    public const string SimplifiedChinese = "zh-CN";

    /// <summary>Language tags the app can display.</summary>
    public static readonly string[] Supported =
    {
        English, French, Spanish, German, Portuguese,
        Japanese, Korean, SimplifiedChinese
    };

    public static bool IsSupported(string lang)
    {
        if (string.IsNullOrEmpty(lang)) return false;
        foreach (var supported in Supported)
        {
            if (supported == lang) return true;
        }
        return false;
    }

    /// <summary>
    /// Maps a raw selection tag to the mode that gets persisted: "System" or a supported tag.
    /// Unknown tags fall back to French, the language the UI is authored in.
    /// </summary>
    public static string NormalizeMode(string lang)
    {
        if (string.IsNullOrEmpty(lang)) return SystemTag;
        if (lang == SystemTag) return SystemTag;
        return IsSupported(lang) ? lang : French;
    }

    /// <summary>
    /// Maps an OS culture name to one of the supported languages.
    /// Falls back to English when the OS language is not supported.
    /// </summary>
    public static string ResolveSystemLanguage(string cultureName)
    {
        if (string.IsNullOrEmpty(cultureName)) return English;
        string[] parts = cultureName.Split('-');
        string tag = parts[0].ToLowerInvariant();
        switch (tag)
        {
            case French: return French;
            case Spanish: return Spanish;
            case German: return German;
            case Portuguese: return Portuguese;
            case Japanese: return Japanese;
            case Korean: return Korean;
            case "zh":
                return parts.Length == 1
                    || parts[1].Equals("CN", StringComparison.OrdinalIgnoreCase)
                    || parts[1].Equals("SG", StringComparison.OrdinalIgnoreCase)
                    || parts[1].Equals("Hans", StringComparison.OrdinalIgnoreCase)
                    ? SimplifiedChinese
                    : English;
            default: return English;
        }
    }
}
