using Skrib;

namespace Skrib.Tests;

/// <summary>
/// Paste without formatting must insert the source's text and nothing else: these tests pin
/// which clipboard flavor wins, and that a whitespace-only clipboard pastes nothing instead
/// of putting blank lines in the document.
/// </summary>
public class PlainTextClipboardTests
{
    private static PlainTextClipboard.Flavor Flavor(string id, string? text) => new(id, text);

    [Fact]
    public void PickPlainText_TakesTheFirstFlavorHoldingText()
    {
        // The caller orders the formats (UnicodeText, then Text): the first one with content wins.
        string? text = PlainTextClipboard.PickPlainText(
            Flavor("StandardTextFormat", "Unicode"),
            Flavor("Text", "plain"));

        Assert.Equal("Unicode", text);
    }

    [Fact]
    public void PickPlainText_FallsBackToTextWhenUnicodeIsAbsent()
    {
        string? text = PlainTextClipboard.PickPlainText(null, Flavor("Text", "legacy"));

        Assert.Equal("legacy", text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void PickPlainText_FallsThroughAFlavorWithoutText(string? empty)
    {
        string? text = PlainTextClipboard.PickPlainText(
            Flavor("StandardTextFormat", empty),
            Flavor("Text", "next"));

        Assert.Equal("next", text);
    }

    [Fact]
    public void PickPlainText_IsNullWhenNoFlavorHoldsText()
    {
        // Copying an image or a file: there is nothing to paste as text.
        Assert.Null(PlainTextClipboard.PickPlainText(null, Flavor("Text", null)));
        Assert.Null(PlainTextClipboard.PickPlainText());
    }

    [Fact]
    public void Normalize_KeepsTabsAndInnerLineBreaks()
    {
        // A pasted table keeps its shape: tabs and line breaks are content.
        Assert.Equal("A\tB\r\nC\tD", PlainTextClipboard.Normalize("A\tB\r\nC\tD"));
    }

    [Fact]
    public void Normalize_DropsOnlyTheTrailingLineBreak()
    {
        // Some sources end their text with a break; inserting it would add a blank line.
        Assert.Equal("line\r\n\r\nlast", PlainTextClipboard.Normalize("line\r\n\r\nlast\r\n"));
        Assert.Equal("text", PlainTextClipboard.Normalize("text\n\n"));
        Assert.Equal("text", PlainTextClipboard.Normalize("text"));
    }

    [Fact]
    public void Normalize_KeepsLeadingAndInnerWhitespace()
    {
        Assert.Equal("  indented\r\n\ttabbed", PlainTextClipboard.Normalize("  indented\r\n\ttabbed "));
    }

    [Fact]
    public void Normalize_IsEmptyForNoText()
    {
        Assert.Equal(string.Empty, PlainTextClipboard.Normalize(null));
        Assert.Equal(string.Empty, PlainTextClipboard.Normalize(""));
    }

    [Theory]
    [InlineData("text", true)]
    [InlineData(" x ", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("   ", false)]
    [InlineData("\r\n\t ", false)]
    public void HasInsertableText_IgnoresAWhitespaceOnlyClipboard(string? text, bool expected)
    {
        // Whitespace-only content would just add blank lines: it is not worth a paste.
        Assert.Equal(expected, PlainTextClipboard.HasInsertableText(text));
    }
}
