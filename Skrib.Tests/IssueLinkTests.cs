using Skrib;

namespace Skrib.Tests;

/// <summary>
/// Guards the prefilled issue link opened from the Settings page: it must target the
/// new issue form, carry the "bug" label, and include the app and Windows versions.
/// </summary>
public class IssueLinkTests
{
    [Fact]
    public void BuildUrl_TargetsTheNewIssueFormWithTheBugLabel()
    {
        var url = IssueLink.BuildUrl("1.0.4.0", "10.0.19045");

        Assert.StartsWith("https://github.com/Gtisseran/Skrib/issues/new?", url);
        Assert.Contains("labels=bug", url);
        Assert.Contains("title=Bug%20report", url);
    }

    [Fact]
    public void BuildUrl_EncodesTheEnvironmentInTheBody()
    {
        var url = IssueLink.BuildUrl("1.0.4.0", "10.0.19045");

        var body = Uri.UnescapeDataString(url[(url.IndexOf("&body=", StringComparison.Ordinal) + 6)..]);

        Assert.Contains("- Skrib: 1.0.4.0", body);
        Assert.Contains("- Windows: 10.0.19045", body);
        Assert.Contains("### Steps to reproduce", body);
    }

    [Fact]
    public void BuildUrl_EncodesASpaceInTheWindowsVersion()
    {
        var url = IssueLink.BuildUrl("1.0.4.0", "Windows 11");

        Assert.DoesNotContain(" ", url);
        Assert.Contains("Windows%2011", url);
    }
}
