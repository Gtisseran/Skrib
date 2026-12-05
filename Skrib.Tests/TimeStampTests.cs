using System.Globalization;
using Skrib;

namespace Skrib.Tests;

/// <summary>
/// F5 inserts the date and time the way the user's system writes them: these tests pin the
/// formatting against fixed cultures, so a changed format string cannot slip through.
/// </summary>
public class TimeStampTests
{
    private static readonly DateTime Moment = new(2026, 12, 5, 14, 32, 0, DateTimeKind.Local);

    [Fact]
    public void Format_FollowsTheCultureShortFormats()
    {
        Assert.Equal("05/12/2026 14:32", TimeStamp.Format(Moment, new CultureInfo("fr-FR")));
        Assert.Equal("12/5/2026 2:32 PM", TimeStamp.Format(Moment, new CultureInfo("en-US")));
        Assert.Equal("5/12/2026 14:32", TimeStamp.Format(Moment, new CultureInfo("es-ES")));
    }

    [Fact]
    public void Format_ContainsBothTheDateAndTheTime()
    {
        var culture = new CultureInfo("fr-FR");
        string text = TimeStamp.Format(Moment, culture);

        Assert.Contains(Moment.ToString("d", culture), text, StringComparison.Ordinal);
        Assert.Contains(Moment.ToString("t", culture), text, StringComparison.Ordinal);
    }

    [Fact]
    public void Format_OnACultureWithoutIsNeverEmpty()
    {
        // An invariant culture still has to produce something insertable.
        Assert.False(string.IsNullOrWhiteSpace(TimeStamp.Format(Moment, CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void Now_UsesTheCurrentCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
            var before = DateTime.Now.AddMinutes(-1);
            string text = TimeStamp.Now(CultureInfo.CurrentCulture);

            // The inserted text carries today's date, in the current culture's short format.
            Assert.Contains(DateTime.Now.ToString("d", CultureInfo.CurrentCulture), text, StringComparison.Ordinal);
            Assert.NotEqual(string.Empty, text);
            Assert.True(DateTime.Now >= before);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
