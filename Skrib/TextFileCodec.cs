using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Skrib;

/// <summary>Encodings the editor can open and write back unchanged.</summary>
public enum TextFileEncoding { Utf8NoBom, Utf8Bom, Utf16Le, Utf16Be, Utf32Le, Utf32Be, Ansi }

/// <summary>Line-ending conventions the editor can open and write back unchanged.</summary>
public enum LineEnding { Lf, CrLf, Cr }

/// <summary>
/// Byte-level text file codec: detects the encoding at open time (BOM, then strict
/// UTF-8 validation, then the legacy ANSI code page) and re-encodes with the same one
/// at save time, so an ANSI or UTF-16 file is no longer silently rewritten as UTF-8.
/// The BOMs are written explicitly: the GetBytes preamble emission of shared Encoding
/// instances is only guaranteed on their first call.
/// Pure C# on purpose: the unit test project compiles this file directly (same
/// contract as SearchHelper / RecentFilesList).
/// </summary>
public static class TextFileCodec
{
    // Strict decode: any invalid byte proves the file is not UTF-8 (legacy ANSI).
    private static readonly UTF8Encoding Utf8Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly UTF8Encoding Utf8Body = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly UnicodeEncoding Utf16LeBody = new(bigEndian: false, byteOrderMark: false);
    private static readonly UnicodeEncoding Utf16BeBody = new(bigEndian: true, byteOrderMark: false);
    private static readonly UTF32Encoding Utf32LeBody = new(bigEndian: false, byteOrderMark: false, throwOnInvalidCharacters: false);
    private static readonly UTF32Encoding Utf32BeBody = new(bigEndian: true, byteOrderMark: false, throwOnInvalidCharacters: false);
    private static readonly byte[] Utf8BomBytes = { 0xEF, 0xBB, 0xBF };
    private static readonly byte[] Utf16LeBomBytes = { 0xFF, 0xFE };
    private static readonly byte[] Utf16BeBomBytes = { 0xFE, 0xFF };
    private static readonly byte[] Utf32LeBomBytes = { 0xFF, 0xFE, 0x00, 0x00 };
    private static readonly byte[] Utf32BeBomBytes = { 0x00, 0x00, 0xFE, 0xFF };
    private static readonly Encoding Ansi = ResolveAnsi();

    public static (string Text, TextFileEncoding Encoding) Decode(byte[] bytes)
    {
        if (StartsWith(bytes, Utf32LeBomBytes))
        {
            return (Utf32LeBody.GetString(bytes, Utf32LeBomBytes.Length, bytes.Length - Utf32LeBomBytes.Length), TextFileEncoding.Utf32Le);
        }
        if (StartsWith(bytes, Utf32BeBomBytes))
        {
            return (Utf32BeBody.GetString(bytes, Utf32BeBomBytes.Length, bytes.Length - Utf32BeBomBytes.Length), TextFileEncoding.Utf32Be);
        }
        if (StartsWith(bytes, Utf8BomBytes))
        {
            return (Utf8Body.GetString(bytes, Utf8BomBytes.Length, bytes.Length - Utf8BomBytes.Length), TextFileEncoding.Utf8Bom);
        }
        if (StartsWith(bytes, Utf16LeBomBytes))
        {
            return (Utf16LeBody.GetString(bytes, 2, bytes.Length - 2), TextFileEncoding.Utf16Le);
        }
        if (StartsWith(bytes, Utf16BeBomBytes))
        {
            return (Utf16BeBody.GetString(bytes, 2, bytes.Length - 2), TextFileEncoding.Utf16Be);
        }
        if (bytes.Length == 0)
        {
            return (string.Empty, TextFileEncoding.Utf8NoBom);
        }
        try
        {
            return (Utf8Strict.GetString(bytes), TextFileEncoding.Utf8NoBom);
        }
        catch (DecoderFallbackException)
        {
            return (Ansi.GetString(bytes), TextFileEncoding.Ansi);
        }
    }

    public static byte[] Encode(string text, TextFileEncoding encoding, LineEnding lineEnding)
    {
        string body = ApplyLineEnding(text, lineEnding);
        return encoding switch
        {
            TextFileEncoding.Utf8Bom => Concat(Utf8BomBytes, Utf8Body.GetBytes(body)),
            TextFileEncoding.Utf16Le => Concat(Utf16LeBomBytes, Utf16LeBody.GetBytes(body)),
            TextFileEncoding.Utf16Be => Concat(Utf16BeBomBytes, Utf16BeBody.GetBytes(body)),
            TextFileEncoding.Utf32Le => Concat(Utf32LeBomBytes, Utf32LeBody.GetBytes(body)),
            TextFileEncoding.Utf32Be => Concat(Utf32BeBomBytes, Utf32BeBody.GetBytes(body)),
            TextFileEncoding.Ansi => Ansi.GetBytes(body),
            _ => Utf8Body.GetBytes(body),
        };
    }

    /// <summary>
    /// Dominant line-ending convention of a decoded file, so a save can reproduce it. A file
    /// with no line break has no convention: CRLF is assumed, Windows' default for notes.
    /// </summary>
    public static LineEnding DetectLineEnding(string? text)
    {
        if (string.IsNullOrEmpty(text)) return LineEnding.CrLf;

        int crlf = 0, lf = 0, cr = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    crlf++;
                    i++;
                }
                else
                {
                    cr++;
                }
            }
            else if (text[i] == '\n')
            {
                lf++;
            }
        }

        if (crlf > 0 && crlf >= lf && crlf >= cr) return LineEnding.CrLf;
        if (lf > 0 && lf >= cr) return LineEnding.Lf;
        if (cr > 0) return LineEnding.Cr;
        return LineEnding.CrLf;
    }

    /// <summary>
    /// Rewrites every line break to <paramref name="lineEnding"/>. The editor hands back a
    /// single CR per break (TextBox normalises on load), so all three forms are accepted.
    /// </summary>
    public static string ApplyLineEnding(string? text, LineEnding lineEnding)
    {
        if (string.IsNullOrEmpty(text)) return text ?? string.Empty;

        string breakText = lineEnding switch
        {
            LineEnding.Lf => "\n",
            LineEnding.Cr => "\r",
            _ => "\r\n",
        };

        var result = new StringBuilder(text.Length + (text.Length / 40));
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n') i++;
                result.Append(breakText);
            }
            else if (c == '\n')
            {
                result.Append(breakText);
            }
            else
            {
                result.Append(c);
            }
        }
        return result.ToString();
    }

    /// <summary>
    /// Short label for the encoding shown in the status bar: "UTF-8", "UTF-8 BOM", "UTF-16 LE",
    /// "UTF-16 BE", "ANSI". Free of any WinUI dependency, like the rest of the codec.
    /// </summary>
    public static string Describe(TextFileEncoding encoding)
    {
        return encoding switch
        {
            TextFileEncoding.Utf8Bom => "UTF-8 BOM",
            TextFileEncoding.Utf16Le => "UTF-16 LE",
            TextFileEncoding.Utf16Be => "UTF-16 BE",
            TextFileEncoding.Utf32Le => "UTF-32 LE",
            TextFileEncoding.Utf32Be => "UTF-32 BE",
            TextFileEncoding.Ansi => "ANSI",
            _ => "UTF-8",
        };
    }

    /// <summary>
    /// Short label for the line-ending convention shown in the status bar: "CRLF", "LF" or "CR".
    /// </summary>
    public static string Describe(LineEnding lineEnding)
    {
        return lineEnding switch
        {
            LineEnding.Lf => "LF",
            LineEnding.Cr => "CR",
            _ => "CRLF",
        };
    }

    private static bool StartsWith(byte[] bytes, byte[] prefix)
    {
        if (bytes.Length < prefix.Length) return false;
        for (int i = 0; i < prefix.Length; i++)
        {
            if (bytes[i] != prefix[i]) return false;
        }
        return true;
    }

    private static byte[] Concat(byte[] head, byte[] body)
    {
        if (head.Length == 0) return body;
        var result = new byte[head.Length + body.Length];
        Buffer.BlockCopy(head, 0, result, 0, head.Length);
        Buffer.BlockCopy(body, 0, result, head.Length, body.Length);
        return result;
    }

    // The ANSI fallback is the legacy *system* code page (GetACP), not a culture-derived
    // one: Encoding.GetEncoding(0) is not a portable "system default" in .NET and the
    // CultureInfo ANSI code page follows the user's UI culture instead. The code pages
    // provider must be registered before .NET can resolve a legacy code page.
    private static Encoding ResolveAnsi()
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(GetACP());
        }
        catch (Exception)
        {
            // A machine without the legacy code pages must never fail to open or save.
            return Utf8Body;
        }
    }

    // The system ANSI code page. Throws off Windows (the DllImport cannot bind), which
    // the caller turns into the UTF-8 fallback.
    [DllImport("kernel32.dll")]
    private static extern int GetACP();
}
