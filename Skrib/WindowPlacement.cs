using System;
using System.Text.Json;

namespace Skrib;

/// <summary>
/// Window geometry remembered across sessions: size, position and maximized state, so Skrib
/// reopens the way it was closed. Deliberately free of any WinUI dependency so the rules stay
/// verifiable headlessly (same contract as RecentFilesList / LineNavigation).
/// </summary>
public static class WindowPlacement
{
    /// <summary>Smallest size a remembered window may have; matches the window's minimum.</summary>
    public const int MinWidth = 600;
    public const int MinHeight = 450;

    /// <summary>One remembered window geometry, in screen pixels (the restore state's).</summary>
    public sealed record Placement(int X, int Y, int Width, int Height, bool IsMaximized);

    /// <summary>
    /// Parses the persisted JSON. A corrupt, missing or unusable value (a size below the
    /// window minimum) yields null, so startup falls back to the default window instead of
    /// opening something the user cannot resize.
    /// </summary>
    public static Placement? Parse(string? json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            var placement = JsonSerializer.Deserialize<Placement>(json);
            return IsUsable(placement) ? placement : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Serializes for LocalSettings.</summary>
    public static string ToJson(Placement placement)
    {
        return JsonSerializer.Serialize(placement);
    }

    /// <summary>
    /// True when the placement can be applied as it is: a real size (at least the window
    /// minimum) and a position that is not absurd. Null never is.
    /// </summary>
    public static bool IsUsable(Placement? placement)
    {
        if (placement is null) return false;
        return placement.Width >= MinWidth
            && placement.Height >= MinHeight
            && Math.Abs((long)placement.X) < 32000
            && Math.Abs((long)placement.Y) < 32000;
    }

    /// <summary>
    /// Clamps a remembered size to the window minimum and to the work area of the display it
    /// lands on, so a window saved on a big screen reopens fully visible on a smaller one.
    /// Returns the size to apply; the position is left to the caller (it keeps the window
    /// where the user put it whenever the size does not have to grow to fit the screen).
    /// </summary>
    public static (int Width, int Height) FitToWorkArea(int width, int height, int workWidth, int workHeight)
    {
        int maxWidth = Math.Max(MinWidth, workWidth);
        int maxHeight = Math.Max(MinHeight, workHeight);
        int fittedWidth = Math.Clamp(width, MinWidth, maxWidth);
        int fittedHeight = Math.Clamp(height, MinHeight, maxHeight);
        return (fittedWidth, fittedHeight);
    }

    /// <summary>
    /// Position to restore for a window of the given size: the remembered one, moved just
    /// enough to keep the whole window inside the work area. Coordinates come from the
    /// restore state, i.e. the normal (non-maximized) bounds, even while maximized.
    /// </summary>
    public static (int X, int Y) FitPosition(int x, int y, int width, int height, int areaX, int areaY, int areaWidth, int areaHeight)
    {
        int maxX = areaX + Math.Max(0, areaWidth - width);
        int maxY = areaY + Math.Max(0, areaHeight - height);
        return (Math.Clamp(x, Math.Min(areaX, maxX), Math.Max(areaX, maxX)),
                Math.Clamp(y, Math.Min(areaY, maxY), Math.Max(areaY, maxY)));
    }
}
