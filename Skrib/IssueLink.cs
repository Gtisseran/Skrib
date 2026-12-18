using System;

namespace Skrib;

/// <summary>
/// Builds the prefilled GitHub issue URL opened from the Settings page.
/// Labels come from the repository labels: "bug" for a problem report and
/// "enhancement" for a feature idea.
/// </summary>
public static class IssueLink
{
    public const string RepositoryUrl = "https://github.com/Gtisseran/Skrib";

    public enum IssueKind
    {
        Bug,
        Idea,
    }

    /// <summary>
    /// Returns the "new issue" URL with the label, a title and a body that already
    /// contains the app version and the Windows version, plus a short template.
    /// </summary>
    public static string BuildUrl(string appVersion, string windowsVersion, IssueKind kind = IssueKind.Bug)
    {
        bool isIdea = kind == IssueKind.Idea;
        string labels = isIdea ? "enhancement" : "bug";
        string title = isIdea ? "Feature request" : "Bug report";

        string body = isIdea
            ? "### What would you like?\n" +
              "\n" +
              "\n" +
              "### Why is it useful?\n" +
              "\n" +
              "\n" +
              "### Environment\n" +
              "- Skrib: " + appVersion + "\n" +
              "- Windows: " + windowsVersion + "\n"
            : "### What happened\n" +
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
            "?labels=" + Uri.EscapeDataString(labels) +
            "&title=" + Uri.EscapeDataString(title) +
            "&body=" + Uri.EscapeDataString(body);
    }
}
