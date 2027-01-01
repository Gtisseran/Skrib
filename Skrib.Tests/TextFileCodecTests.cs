using System.Runtime.InteropServices;
using System.Text;
using Skrib;

namespace Skrib.Tests;

public class TextFileCodecLabelTests
{
    /// <summary>
    /// The status-bar label names what the next save will write: it must never fall through
    /// to a generic "UTF-8" for another encoding, nor to "CRLF" for another line ending.
    /// </summary>
    [Fact]
    public void Describe_GivesADistinctLabelPerEncodingAndLineEnding()
    {
        var encodings = Enum.GetValues<TextFileEncoding>().Select(TextFileCodec.Describe).ToList();
        Assert.Equal(encodings.Count, encodings.Distinct().Count());
        Assert.Equal("UTF-8", TextFileCodec.Describe(TextFileEncoding.Utf8NoBom));
        Assert.Equal("ANSI", TextFileCodec.Describe(TextFileEncoding.Ansi));

        var endings = Enum.GetValues<LineEnding>().Select(TextFileCodec.Describe).ToList();
        Assert.Equal(endings.Count, endings.Distinct().Count());
        Assert.Equal("CRLF", TextFileCodec.Describe(LineEnding.CrLf));
        Assert.Equal("LF", TextFileCodec.Describe(LineEnding.Lf));
        Assert.Equal("CR", TextFileCodec.Describe(LineEnding.Cr));
    }
}

public class TextFileCodecTests
{
    // The real system ANSI code page, the one the codec must use for legacy files.
    [DllImport("kernel32.dll")]
    private static extern int GetACP();

    [Fact]
    public void Decode_InvalidUtf8_UsesTheSystemAnsiCodePage()
    {
        if (!OperatingSystem.IsWindows()) return;

        // 0xE9 is invalid on its own in UTF-8, so the bytes take the ANSI path; the
        // decoded text must match what the *system* code page produces (not UTF-8, and
        // not a code page derived from the user's UI culture).
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var bytes = new byte[] { 0xE9, 0x41 };

        var (text, encoding) = TextFileCodec.Decode(bytes);

        Assert.Equal(TextFileEncoding.Ansi, encoding);
        Assert.Equal(Encoding.GetEncoding(GetACP()).GetString(bytes), text);
    }

    [Fact]
    public void Decode_Utf8Bom_IsDetectedAndStripped()
    {
        var (text, encoding) = TextFileCodec.Decode(new byte[] { 0xEF, 0xBB, 0xBF, 0x61, 0x62 });
        Assert.Equal("ab", text);
        Assert.Equal(TextFileEncoding.Utf8Bom, encoding);
    }

    [Fact]
    public void Decode_Utf16LeBom_IsDetected()
    {
        var (text, encoding) = TextFileCodec.Decode(new byte[] { 0xFF, 0xFE, 0x61, 0x00 });
        Assert.Equal("a", text);
        Assert.Equal(TextFileEncoding.Utf16Le, encoding);
    }

    [Fact]
    public void Decode_Utf16BeBom_IsDetected()
    {
        var (text, encoding) = TextFileCodec.Decode(new byte[] { 0xFE, 0xFF, 0x00, 0x61 });
        Assert.Equal("a", text);
        Assert.Equal(TextFileEncoding.Utf16Be, encoding);
    }

    [Fact]
    public void Decode_Utf32Boms_AreDetectedInsteadOfUtf16()
    {
        var le = TextFileCodec.Decode(new byte[] { 0xFF, 0xFE, 0x00, 0x00, 0x61, 0x00, 0x00, 0x00 });
        var be = TextFileCodec.Decode(new byte[] { 0x00, 0x00, 0xFE, 0xFF, 0x00, 0x00, 0x00, 0x61 });

        Assert.Equal(("a", TextFileEncoding.Utf32Le), le);
        Assert.Equal(("a", TextFileEncoding.Utf32Be), be);
    }

    [Fact]
    public void Decode_PlainUtf8_IsUtf8WithoutBom()
    {
        const string text = "héllo — 文";
        var (decoded, encoding) = TextFileCodec.Decode(Encoding.UTF8.GetBytes(text));
        Assert.Equal(text, decoded);
        Assert.Equal(TextFileEncoding.Utf8NoBom, encoding);
    }

    [Fact]
    public void Decode_Empty_IsUtf8WithoutBom()
    {
        var (text, encoding) = TextFileCodec.Decode(Array.Empty<byte>());
        Assert.Equal(string.Empty, text);
        Assert.Equal(TextFileEncoding.Utf8NoBom, encoding);
    }

    [Fact]
    public void Decode_InvalidUtf8_FallsBackToAnsi()
    {
        // 0xE9 alone is invalid UTF-8 but valid ANSI; one byte decodes to one char
        // on every legacy code page, so the assertion stays machine-independent.
        var (text, encoding) = TextFileCodec.Decode(new byte[] { 0xE9 });
        Assert.Equal(TextFileEncoding.Ansi, encoding);
        Assert.Single(text);
    }

    [Fact]
    public void Encode_DecodeRoundTrip_PreservesText()
    {
        const string text = "Skrib — naïve 文字 \U0001F389\nline2";
        foreach (var encoding in new[]
                 {
                     TextFileEncoding.Utf8NoBom,
                     TextFileEncoding.Utf8Bom,
                     TextFileEncoding.Utf16Le,
                     TextFileEncoding.Utf16Be,
                     TextFileEncoding.Utf32Le,
                     TextFileEncoding.Utf32Be,
                 })
        {
            var (decoded, detected) = TextFileCodec.Decode(TextFileCodec.Encode(text, encoding, LineEnding.Lf));
            Assert.Equal(text, decoded);
            Assert.Equal(encoding, detected);
        }
    }

    [Fact]
    public void Decode_EncodeRoundTrip_PreservesAnsiBytes()
    {
        // ANSI output depends on the machine code page; the invariant is that the
        // decoded text encodes back to the exact same bytes.
        var bytes = new byte[] { 0xE9, 0x41 };
        var (text, encoding) = TextFileCodec.Decode(bytes);
        Assert.Equal(TextFileEncoding.Ansi, encoding);
        Assert.Equal(bytes, TextFileCodec.Encode(text, encoding, LineEnding.CrLf));
    }

    [Fact]
    public void DetectLineEnding_RecognisesEachConvention()
    {
        Assert.Equal(LineEnding.Lf, TextFileCodec.DetectLineEnding("a\nb\nc"));
        Assert.Equal(LineEnding.CrLf, TextFileCodec.DetectLineEnding("a\r\nb\r\nc"));
        Assert.Equal(LineEnding.Cr, TextFileCodec.DetectLineEnding("a\rb\rc"));
    }

    [Fact]
    public void DetectLineEnding_UsesTheDominantConvention()
    {
        // Two LF against one CRLF: the file is a Unix file with a stray Windows break.
        Assert.Equal(LineEnding.Lf, TextFileCodec.DetectLineEnding("a\nb\nc\r\nd"));
        Assert.Equal(LineEnding.CrLf, TextFileCodec.DetectLineEnding("a\r\nb\r\nc\nd"));
        Assert.Equal(LineEnding.Cr, TextFileCodec.DetectLineEnding("a\rb\rc\nd"));
        // A lone CRLF is not a pair of breaks.
        Assert.Equal(LineEnding.CrLf, TextFileCodec.DetectLineEnding("a\r\nb"));
    }

    [Fact]
    public void DetectLineEnding_DefaultsToCrLfWithoutAnyBreak()
    {
        Assert.Equal(LineEnding.CrLf, TextFileCodec.DetectLineEnding("single line"));
        Assert.Equal(LineEnding.CrLf, TextFileCodec.DetectLineEnding(string.Empty));
        Assert.Equal(LineEnding.CrLf, TextFileCodec.DetectLineEnding(null));
    }

    [Fact]
    public void ApplyLineEnding_NormalisesTheEditorCrBreaks()
    {
        // The TextBox hands back a single CR per break, whatever the file used.
        Assert.Equal("a\nb", TextFileCodec.ApplyLineEnding("a\rb", LineEnding.Lf));
        Assert.Equal("a\r\nb", TextFileCodec.ApplyLineEnding("a\rb", LineEnding.CrLf));
        Assert.Equal("a\rb", TextFileCodec.ApplyLineEnding("a\rb", LineEnding.Cr));
        // Input breaks of any form are collapsed to one break each.
        Assert.Equal("a\nb\nc", TextFileCodec.ApplyLineEnding("a\r\nb\nc", LineEnding.Lf));
        Assert.Equal("a\r\nb", TextFileCodec.ApplyLineEnding("a\r\nb", LineEnding.CrLf));
    }

    [Fact]
    public void Save_PreservesLfBytesAfterTheEditorNormalisedTheBreaks()
    {
        // The regression this guards: opening an LF file and saving it back wrote CRLF.
        var original = Encoding.UTF8.GetBytes("# Title\n\ntext\n");
        var (text, encoding) = TextFileCodec.Decode(original);
        var ending = TextFileCodec.DetectLineEnding(text);

        // What the TextBox holds: every break is a single CR.
        string editorText = text.Replace("\r\n", "\r").Replace("\n", "\r");

        Assert.Equal(original, TextFileCodec.Encode(editorText, encoding, ending));
    }

    [Fact]
    public void Save_PreservesCrLfBytesAfterTheEditorNormalisedTheBreaks()
    {
        var original = Encoding.UTF8.GetBytes("# Title\r\n\r\ntext\r\n");
        var (text, encoding) = TextFileCodec.Decode(original);
        var ending = TextFileCodec.DetectLineEnding(text);

        string editorText = text.Replace("\r\n", "\r").Replace("\n", "\r");

        Assert.Equal(original, TextFileCodec.Encode(editorText, encoding, ending));
    }

    [Fact]
    public void Save_PreservesTheDominantConventionOfAMixedFile()
    {
        var original = Encoding.UTF8.GetBytes("a\nb\nc\r\nd");
        var (text, encoding) = TextFileCodec.Decode(original);
        var ending = TextFileCodec.DetectLineEnding(text);

        string editorText = text.Replace("\r\n", "\r").Replace("\n", "\r");
        var saved = TextFileCodec.Encode(editorText, encoding, ending);

        // Mixed input is unified on the dominant convention rather than kept as is.
        Assert.Equal(Encoding.UTF8.GetBytes("a\nb\nc\nd"), saved);
    }
}
