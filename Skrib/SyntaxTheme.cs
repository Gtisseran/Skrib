using System;

namespace Skrib;

/// <summary>An sRGB color, kept free of WinUI types so the palettes stay testable headlessly.</summary>
public readonly record struct SyntaxRgb(byte R, byte G, byte B);

/// <summary>
/// One highlighting palette for one app theme (light or dark). Every token kind has a color;
/// Monochrome reuses the base text color and relies on weight and italics instead of color.
/// </summary>
public sealed class SyntaxPalette
{
    public required SyntaxRgb Text { get; init; }
    public required SyntaxRgb Keyword { get; init; }
    public required SyntaxRgb String { get; init; }
    public required SyntaxRgb Comment { get; init; }
    public required SyntaxRgb Number { get; init; }
    public required SyntaxRgb Type { get; init; }
    public required SyntaxRgb Function { get; init; }
    public required SyntaxRgb Operator { get; init; }
    public required SyntaxRgb Literal { get; init; }
    public required SyntaxRgb Property { get; init; }

    /// <summary>The monochrome theme also makes keywords semi-bold.</summary>
    public bool KeywordsBold { get; init; }

    public SyntaxRgb For(SyntaxKind kind)
    {
        return kind switch
        {
            SyntaxKind.Keyword => Keyword,
            SyntaxKind.String => String,
            SyntaxKind.Comment => Comment,
            SyntaxKind.Number => Number,
            SyntaxKind.Type => Type,
            SyntaxKind.Function => Function,
            SyntaxKind.Operator => Operator,
            SyntaxKind.Literal => Literal,
            SyntaxKind.Property => Property,
            _ => Text,
        };
    }
}

/// <summary>
/// The highlighting themes. Each theme has a light and a dark palette; colors stay readable on
/// the matching editor background (#FFFFFF light / #202020 dark). Deliberately free of any
/// WinUI dependency so contrast stays verifiable headlessly.
/// </summary>
public static class SyntaxThemes
{
    public const string SoftKey = "Soft";
    public const string VividKey = "Vivid";
    public const string MonoKey = "Mono";
    public const string DefaultKey = SoftKey;

    public static readonly string[] Keys = { SoftKey, VividKey, MonoKey };

    /// <summary>Minimum WCAG contrast ratio of a token color against the editor background.</summary>
    public const double MinContrast = 4.5;

    public static string NormalizeKey(string? key)
    {
        foreach (string candidate in Keys)
        {
            if (string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase)) return candidate;
        }
        return DefaultKey;
    }

    public static string NameId(string key) => "syntax.theme." + NormalizeKey(key).ToLowerInvariant();

    public static SyntaxRgb EditorBackground(bool dark) => dark ? new SyntaxRgb(0x20, 0x20, 0x20) : new SyntaxRgb(0xFF, 0xFF, 0xFF);

    public static SyntaxPalette Get(string? key, bool dark)
    {
        string normalized = NormalizeKey(key);
        if (normalized == MonoKey)
        {
            SyntaxRgb ink = dark ? new SyntaxRgb(0xF0, 0xF0, 0xF0) : new SyntaxRgb(0x1A, 0x1A, 0x1A);
            return new SyntaxPalette
            {
                Text = ink, Keyword = ink, String = ink, Comment = ink, Number = ink,
                Type = ink, Function = ink, Operator = ink, Literal = ink, Property = ink,
                KeywordsBold = true,
            };
        }
        if (normalized == VividKey) return dark ? VividDark : VividLight;
        return dark ? SoftDark : SoftLight;
    }

    private static readonly SyntaxPalette SoftLight = new()
    {
        Text = new SyntaxRgb(0x1A, 0x1A, 0x1A),
        Keyword = new SyntaxRgb(0x1F, 0x3E, 0x9E),
        String = new SyntaxRgb(0x9B, 0x2C, 0x1F),
        Comment = new SyntaxRgb(0x3A, 0x6B, 0x45),
        Number = new SyntaxRgb(0x8A, 0x4B, 0x00),
        Type = new SyntaxRgb(0x0B, 0x65, 0x65),
        Function = new SyntaxRgb(0x5B, 0x2E, 0x91),
        Operator = new SyntaxRgb(0x4D, 0x4D, 0x4D),
        Literal = new SyntaxRgb(0x9A, 0x1B, 0x6E),
        Property = new SyntaxRgb(0x23, 0x57, 0x89),
    };

    private static readonly SyntaxPalette SoftDark = new()
    {
        Text = new SyntaxRgb(0xF0, 0xF0, 0xF0),
        Keyword = new SyntaxRgb(0x6C, 0xB6, 0xFF),
        String = new SyntaxRgb(0xE0, 0x9A, 0x7E),
        Comment = new SyntaxRgb(0x8A, 0xB0, 0x8A),
        Number = new SyntaxRgb(0xC7, 0xD6, 0x9B),
        Type = new SyntaxRgb(0x5C, 0xC8, 0xBE),
        Function = new SyntaxRgb(0xE2, 0xC8, 0x8A),
        Operator = new SyntaxRgb(0xC8, 0xC8, 0xC8),
        Literal = new SyntaxRgb(0xD6, 0x9A, 0xD9),
        Property = new SyntaxRgb(0x8F, 0xC1, 0xE3),
    };

    private static readonly SyntaxPalette VividLight = new()
    {
        Text = new SyntaxRgb(0x00, 0x00, 0x00),
        Keyword = new SyntaxRgb(0x00, 0x33, 0xCC),
        String = new SyntaxRgb(0xBD, 0x1A, 0x0F),
        Comment = new SyntaxRgb(0x1E, 0x6B, 0x2E),
        Number = new SyntaxRgb(0xA6, 0x3A, 0x00),
        Type = new SyntaxRgb(0x00, 0x6B, 0x75),
        Function = new SyntaxRgb(0x7A, 0x1F, 0xA2),
        Operator = new SyntaxRgb(0x22, 0x22, 0x22),
        Literal = new SyntaxRgb(0xB0, 0x00, 0x6E),
        Property = new SyntaxRgb(0x00, 0x5A, 0x9E),
    };

    private static readonly SyntaxPalette VividDark = new()
    {
        Text = new SyntaxRgb(0xFF, 0xFF, 0xFF),
        Keyword = new SyntaxRgb(0x5A, 0xA7, 0xFF),
        String = new SyntaxRgb(0xFF, 0x9B, 0x73),
        Comment = new SyntaxRgb(0x7F, 0xB7, 0x7F),
        Number = new SyntaxRgb(0xB8, 0xE9, 0x86),
        Type = new SyntaxRgb(0x3E, 0xE0, 0xD0),
        Function = new SyntaxRgb(0xF2, 0xD0, 0x6B),
        Operator = new SyntaxRgb(0xE0, 0xE0, 0xE0),
        Literal = new SyntaxRgb(0xE5, 0x8C, 0xEB),
        Property = new SyntaxRgb(0x7C, 0xC4, 0xFF),
    };

    /// <summary>WCAG 2 contrast ratio between two opaque colors (1 to 21).</summary>
    public static double ContrastRatio(SyntaxRgb a, SyntaxRgb b)
    {
        double la = RelativeLuminance(a);
        double lb = RelativeLuminance(b);
        double lighter = Math.Max(la, lb);
        double darker = Math.Min(la, lb);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double RelativeLuminance(SyntaxRgb color)
    {
        return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
    }

    private static double Channel(byte value)
    {
        double s = value / 255.0;
        return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }
}
