using System.Text;
using Skrib;

namespace Skrib.Tests;

/// <summary>
/// A change made by another program must never be overwritten silently nor reloaded over
/// unsaved edits: these tests pin the timestamp comparison against a real file and the
/// decision taken for each state of the document.
/// </summary>
public class ExternalChangeTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "skrib-external-change-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_directory, "notes.md");

    public ExternalChangeTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try { Directory.Delete(_directory, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void IsNewerThanKnown_FalseForTheVersionTheEditorSaved()
    {
        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("saved"));
        var known = File.GetLastWriteTimeUtc(FilePath);

        Assert.False(ExternalChange.IsNewerThanKnown(FilePath, known));
    }

    [Fact]
    public void IsNewerThanKnown_TrueAfterAnotherProgramWritesTheFile()
    {
        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("saved"));
        var known = File.GetLastWriteTimeUtc(FilePath);

        File.WriteAllText(FilePath, "edited elsewhere");
        File.SetLastWriteTimeUtc(FilePath, known.AddSeconds(5));

        Assert.True(ExternalChange.IsNewerThanKnown(FilePath, known));
    }

    [Fact]
    public void IsNewerThanKnown_IgnoresAChangeWithinTheSameSecond()
    {
        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("saved"));
        var known = File.GetLastWriteTimeUtc(FilePath);
        File.SetLastWriteTimeUtc(FilePath, known.AddMilliseconds(-200));

        // The file system's coarse timestamps: a change inside the save's own second is ours.
        Assert.False(ExternalChange.IsNewerThanKnown(FilePath, known));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void IsNewerThanKnown_FalseWithoutAPath(string? path)
    {
        Assert.False(ExternalChange.IsNewerThanKnown(path, DateTime.UtcNow));
    }

    [Fact]
    public void IsNewerThanKnown_FalseWhenTheFileIsGone()
    {
        // Deleted by another program: there is nothing to reload (saving would recreate it).
        Assert.False(ExternalChange.IsNewerThanKnown(FilePath, DateTime.UtcNow));
    }

    [Theory]
    [InlineData("C:\\notes\\a.md", true, false, ExternalChange.Decision.OfferReload)]
    [InlineData("C:\\notes\\a.md", true, true, ExternalChange.Decision.Warn)]
    [InlineData("C:\\notes\\a.md", false, false, ExternalChange.Decision.Ignore)]
    [InlineData(null, true, false, ExternalChange.Decision.Ignore)]
    [InlineData("", true, true, ExternalChange.Decision.Ignore)]
    public void Decide_WarnsOnlyOnAnUnsavedDocument(string? path, bool changed, bool modified, ExternalChange.Decision expected)
    {
        Assert.Equal(expected, ExternalChange.Decide(path, changed, modified));
    }

    [Fact]
    public void IsSameText_MatchesTheEditorExactly()
    {
        Assert.True(ExternalChange.IsSameText("a\r\nb", "a\r\nb"));
        Assert.False(ExternalChange.IsSameText("a\r\nb", "a\nb"));
        Assert.False(ExternalChange.IsSameText(null, "a"));
    }

    /// <summary>
    /// The realtime subscription reports a write from another program, and stops reporting
    /// once the document is replaced.
    /// </summary>
    [Fact]
    public void FileWatcher_ReportsAnExternalWriteAndStopsOnStop()
    {
        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("first"));
        using var watcher = new FileWatcher();
        watcher.Watch(FilePath);
        Assert.True(watcher.IsWatching);

        File.WriteAllText(FilePath, "edited elsewhere");
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (watcher.LastExternalChange is null && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(50);
        }
        Assert.NotNull(watcher.LastExternalChange);

        watcher.Stop();
        Assert.False(watcher.IsWatching);
        Assert.Null(watcher.LastExternalChange);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void FileWatcher_StaysInactiveWithoutAPath(string? path)
    {
        // An untitled document, or a path the system cannot watch: the feature is just off.
        using var watcher = new FileWatcher();
        watcher.Watch(path);
        Assert.False(watcher.IsWatching);
    }
}
