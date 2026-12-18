using System;

namespace Skrib;

/// <summary>
/// Builds the prefilled GitHub issue URL opened from the Settings page.
/// Labels come from the repository labels: "bug" for a problem report.
/// </summary>
public static class IssueLink
{
    public const string RepositoryUrl = "https://github.com/Gtisseran/Skrib";
    public const string Labels = "bug";
    public const string Title = "Bug report";

    /// <summary>
    /// Returns the "new issue" URL with the label, a title and a body that already
    /// contains the app version and the Windows version, plus a short template.
    /// </summary>
    public static string BuildUrl(string appVersion, string windowsVersion)
    {
        var body =
            "### What happened\n" +
            "\n" +
            "\n" +
            "### What you expected\n" +
            "\n" +
            "\n" +
            "### Steps to reproduce\n" +
            "1. \n" +
            "2. \n" +
            "\n" +
            "### Environment\n" +
            "- Skrib: " + appVersion + "\n" +
            "- Windows: " + windowsVersion + "\n";

        return RepositoryUrl + "/issues/new" +
            "?labels=" + Uri.EscapeDataString(Labels) +
            "&title=" + Uri.EscapeDataString(Title) +
            "&body=" + Uri.EscapeDataString(body);
    }
}
