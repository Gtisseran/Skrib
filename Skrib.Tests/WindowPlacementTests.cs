using Skrib;

namespace Skrib.Tests;

/// <summary>
/// The remembered window geometry drives what the user sees on every launch: these tests pin
/// the fallback to the default window (corrupt or unusable settings), and the fitting that
/// keeps a window saved on one screen from reopening off-screen on another.
/// </summary>
public class WindowPlacementTests
{
    [Fact]
    public void Parse_RoundTripsAPlacement()
    {
        var placement = new WindowPlacement.Placement(120, 80, 1024, 700, true);

        var parsed = WindowPlacement.Parse(WindowPlacement.ToJson(placement));

        Assert.Equal(placement, parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"X\":1}")]
    public void Parse_IsNullForMissingOrCorruptSettings(string? json)
    {
        // A bad value must never stop the window from opening.
        Assert.Null(WindowPlacement.Parse(json));
    }

    [Theory]
    [InlineData(100, 100, 599, 700, false)]  // narrower than the window minimum
    [InlineData(100, 100, 1024, 449, false)] // shorter than the window minimum
    [InlineData(100, 100, 0, 0, false)]
    [InlineData(40000, 100, 1024, 700, false)] // position from a broken display setup
    [InlineData(100, -40000, 1024, 700, false)]
    public void Parse_RejectsAnUnusablePlacement(int x, int y, int width, int height, bool maximized)
    {
        var json = WindowPlacement.ToJson(new WindowPlacement.Placement(x, y, width, height, maximized));

        Assert.Null(WindowPlacement.Parse(json));
    }

    [Fact]
    public void IsUsable_ChecksTheMinimumSizeAndAPlausiblePosition()
    {
        Assert.True(WindowPlacement.IsUsable(new WindowPlacement.Placement(-1800, 0, 600, 450, false)));
        Assert.False(WindowPlacement.IsUsable(new WindowPlacement.Placement(0, 0, 500, 450, false)));
        Assert.False(WindowPlacement.IsUsable(null));
        // Being maximized does not make a bad size good: the restore size is what gets applied.
        Assert.False(WindowPlacement.IsUsable(new WindowPlacement.Placement(0, 0, 300, 200, true)));
    }

    [Fact]
    public void FitToWorkArea_KeepsAFittingSize()
    {
        Assert.Equal((1024, 700), WindowPlacement.FitToWorkArea(1024, 700, 1920, 1040));
    }

    [Fact]
    public void FitToWorkArea_ShrinksAWindowSavedOnABiggerScreen()
    {
        Assert.Equal((1280, 720), WindowPlacement.FitToWorkArea(2560, 1440, 1280, 720));
    }

    [Fact]
    public void FitToWorkArea_NeverGoesBelowTheWindowMinimum()
    {
        Assert.Equal((WindowPlacement.MinWidth, WindowPlacement.MinHeight),
            WindowPlacement.FitToWorkArea(400, 300, 1920, 1040));
        // A work area smaller than the minimum still yields the minimum: the window stays usable.
        Assert.Equal((WindowPlacement.MinWidth, WindowPlacement.MinHeight),
            WindowPlacement.FitToWorkArea(800, 600, 400, 300));
    }

    [Fact]
    public void FitPosition_KeepsAPositionInsideTheWorkArea()
    {
        Assert.Equal((120, 80), WindowPlacement.FitPosition(120, 80, 1024, 700, 0, 0, 1920, 1040));
    }

    [Fact]
    public void FitPosition_BringsBackAWindowSavedOffScreen()
    {
        // Saved on the 2560-wide screen on the right, reopened on a 1280-wide primary display.
        var (x, y) = WindowPlacement.FitPosition(2000, 900, 1024, 700, 0, 0, 1280, 720);

        Assert.Equal(1280 - 1024, x);
        Assert.Equal(720 - 700, y);
    }

    [Fact]
    public void FitPosition_HandlesANegativeOriginAndAWindowWiderThanTheScreen()
    {
        // Secondary display to the left: the work area starts at a negative X.
        Assert.Equal((-1800, 0), WindowPlacement.FitPosition(-1800, 0, 1024, 700, -1920, 0, 1920, 1040));
        // Wider than the screen: it is pinned to the work area's origin, not pushed off it.
        Assert.Equal((0, 0), WindowPlacement.FitPosition(-50, -50, 2000, 1400, 0, 0, 1280, 720));
    }
}
