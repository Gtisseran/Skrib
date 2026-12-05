using System.Globalization;

namespace Skrib;

/// <summary>
/// Text inserted by "Time/date" (F5): the Windows Notepad convention, the local date and time
/// in the user's own short formats. Deliberately free of any WinUI dependency so the format
/// stays verifiable headlessly (same contract as LineNavigation / TextFileCodec).
/// </summary>
public static class TimeStamp
{
    /// <summary>
    /// Date and time now, for example "05/12/2026 14:32" in French. Both halves follow
    /// <paramref name="culture"/>, so the result reads the way the user's system does.
    /// </summary>
    public static string Now(CultureInfo culture)
    {
        return Format(System.DateTime.Now, culture);
    }

    /// <summary>Same shape as <see cref="Now"/>, for a given instant (the format is testable).</summary>
    public static string Format(System.DateTime time, CultureInfo culture)
    {
        culture ??= CultureInfo.CurrentCulture;
        return time.ToString("g", culture);
    }
}
