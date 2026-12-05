using Skrib;

namespace Skrib.Tests;

/// <summary>
/// Go to line maps a typed number onto the caret: these tests pin that mapping against the
/// same line-start list the status bar uses, including the out-of-range cases that must
/// leave the caret alone instead of jumping to a guessed offset.
/// </summary>
public class LineNavigationTests
{
    // "abc\ndef\n\nghi": line starts at 0, 4, 8, 9.
    private static readonly int[] Starts = { 0, 4, 8, 9 };

    [Fact]
    public void GetLineStart_ReturnsTheOffsetOfTheRequestedLine()
    {
        Assert.Equal(0, LineNavigation.GetLineStart(Starts, 1));
        Assert.Equal(4, LineNavigation.GetLineStart(Starts, 2));
        Assert.Equal(8, LineNavigation.GetLineStart(Starts, 3));
        Assert.Equal(9, LineNavigation.GetLineStart(Starts, 4));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(5)]
    public void GetLineStart_IsMinusOneOutsideTheDocument(int lineNumber)
    {
        Assert.Equal(-1, LineNavigation.GetLineStart(Starts, lineNumber));
    }

    [Fact]
    public void GetLineStart_IsMinusOneWithoutStarts()
    {
        Assert.Equal(-1, LineNavigation.GetLineStart(Array.Empty<int>(), 1));
        Assert.Equal(-1, LineNavigation.GetLineStart(null, 1));
    }

    [Fact]
    public void GetLineNumber_FindsTheLineTheCaretIsOn()
    {
        Assert.Equal(1, LineNavigation.GetLineNumber(Starts, 0));
        Assert.Equal(1, LineNavigation.GetLineNumber(Starts, 3));
        Assert.Equal(2, LineNavigation.GetLineNumber(Starts, 4));
        Assert.Equal(2, LineNavigation.GetLineNumber(Starts, 7));
        // Line 3 is the empty line between "def" and "ghi".
        Assert.Equal(3, LineNavigation.GetLineNumber(Starts, 8));
        Assert.Equal(4, LineNavigation.GetLineNumber(Starts, 9));
    }

    [Fact]
    public void GetLineNumber_ClampsAPositionOutsideTheDocument()
    {
        Assert.Equal(1, LineNavigation.GetLineNumber(Starts, -10));
        Assert.Equal(4, LineNavigation.GetLineNumber(Starts, 1000));
        Assert.Equal(1, LineNavigation.GetLineNumber(Array.Empty<int>(), 42));
    }

    [Theory]
    [InlineData("12", 12)]
    [InlineData(" 12 ", 12)]
    [InlineData("1", 1)]
    [InlineData("9999", 9999)]
    public void ParseLineNumber_AcceptsAPositiveInteger(string input, int expected)
    {
        Assert.Equal(expected, LineNavigation.ParseLineNumber(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0")]
    [InlineData("-2")]
    [InlineData("2.5")]
    [InlineData("abc")]
    [InlineData("+3")]
    [InlineData("12abc")]
    public void ParseLineNumber_RejectsAnythingElse(string? input)
    {
        Assert.Equal(-1, LineNavigation.ParseLineNumber(input));
    }

    /// <summary>
    /// The line starts are built by the caret info, which splits on LF (the TextBox
    /// normalises CRLF to CR on load): the mapping must match that list exactly.
    /// </summary>
    [Fact]
    public void GetLineStart_AgreesWithTheLineStartsBuiltFromAText()
    {
        const string text = "hé\r\nligne 2\r\n\r\ndernière";

        var starts = new List<int> { 0 };
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n') starts.Add(i + 1);
        }

        Assert.Equal(2, LineNavigation.GetLineNumber(starts, starts[1]));
        Assert.Equal(starts[3], LineNavigation.GetLineStart(starts, 4));
        Assert.Equal(-1, LineNavigation.GetLineStart(starts, 5));
    }
}
