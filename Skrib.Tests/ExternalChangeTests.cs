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
    public void WriteTimeUtc_IsTheReferenceOfTheOpenFile()
    {
        // Untitled or missing file: no timestamp, so the periodic check never compares one.
        Assert.Null(ExternalChange.WriteTimeUtc(null));
        Assert.Null(ExternalChange.WriteTimeUtc(""));
        Assert.Null(ExternalChange.WriteTimeUtc(FilePath));

        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("saved"));
        Assert.Equal(File.GetLastWriteTimeUtc(FilePath), ExternalChange.WriteTimeUtc(FilePath));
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
    /// What the periodic check does on each tick: the reference timestamp of the version the
    /// editor holds is compared with the disk, and a later version is reported.
    /// </summary>
    [Fact]
    public void PeriodicCheck_ReportsOnlyAVersionWrittenAfterTheReference()
    {
        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("first"));
        var reference = File.GetLastWriteTimeUtc(FilePath);

        // Tick right after the document was opened or saved: nothing changed.
        Assert.False(ExternalChange.IsNewerThanKnown(FilePath, reference));

        // Another program rewrites the file between two ticks.
        File.WriteAllText(FilePath, "edited elsewhere");
        File.SetLastWriteTimeUtc(FilePath, reference.AddSeconds(5));
        Assert.True(ExternalChange.IsNewerThanKnown(FilePath, reference));
        Assert.Equal(ExternalChange.Decision.OfferReload,
            ExternalChange.Decide(FilePath, ExternalChange.IsNewerThanKnown(FilePath, reference), false));

        // "Keep my version" moves the reference to the dismissed version: no more prompts for it,
        // but a later rewrite is reported again.
        var dismissed = File.GetLastWriteTimeUtc(FilePath);
        Assert.False(ExternalChange.IsNewerThanKnown(FilePath, dismissed));
        File.SetLastWriteTimeUtc(FilePath, dismissed.AddSeconds(5));
        Assert.True(ExternalChange.IsNewerThanKnown(FilePath, dismissed));
    }
}
