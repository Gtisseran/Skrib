using System.Text;
using Skrib;

namespace Skrib.Tests;

/// <summary>
/// A change made by another program must never be overwritten silently, nor reloaded over
/// unsaved edits, nor ignored when the file disappears: these tests pin the timestamp
/// comparison against a real file and the decision taken for each state of the document.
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

    /// <summary>
    /// What the periodic check does on each tick: the reference timestamp of the version the
    /// editor holds is compared with the disk, and a later version is reported.
    /// </summary>
    [Fact]
    public void DecideOnDisk_ReportsOnlyAVersionWrittenAfterTheReference()
    {
        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("first"));
        var reference = File.GetLastWriteTimeUtc(FilePath);

        // Tick right after the document was opened or saved: nothing changed.
        Assert.Equal(ExternalChange.Decision.Ignore,
            ExternalChange.DecideOnDisk(FilePath, reference, isModified: true));

        // Another program rewrites the file between two ticks.
        File.WriteAllText(FilePath, "edited elsewhere");
        File.SetLastWriteTimeUtc(FilePath, reference.AddSeconds(5));
        Assert.Equal(ExternalChange.Decision.OfferReload,
            ExternalChange.DecideOnDisk(FilePath, reference, isModified: false));
        Assert.Equal(ExternalChange.Decision.Warn,
            ExternalChange.DecideOnDisk(FilePath, reference, isModified: true));

        // "Keep my version" moves the reference to the dismissed version: no more prompts for it,
        // but a later rewrite is reported again.
        var dismissed = File.GetLastWriteTimeUtc(FilePath);
        Assert.Equal(ExternalChange.Decision.Ignore,
            ExternalChange.DecideOnDisk(FilePath, dismissed, isModified: true));
        File.SetLastWriteTimeUtc(FilePath, dismissed.AddSeconds(5));
        Assert.Equal(ExternalChange.Decision.Warn,
            ExternalChange.DecideOnDisk(FilePath, dismissed, isModified: true));
    }

    [Fact]
    public void DecideOnDisk_IgnoresAChangeWithinTheSameInstant()
    {
        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("saved"));
        var known = File.GetLastWriteTimeUtc(FilePath);
        File.SetLastWriteTimeUtc(FilePath, known.AddMilliseconds(-200));

        // The file system's coarse timestamps: a change inside the save's own instant is ours.
        Assert.Equal(ExternalChange.Decision.Ignore,
            ExternalChange.DecideOnDisk(FilePath, known, isModified: false));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void DecideOnDisk_IgnoresAnUntitledDocument(string? path)
    {
        Assert.Equal(ExternalChange.Decision.Ignore,
            ExternalChange.DecideOnDisk(path, DateTime.UtcNow, isModified: true));
    }

    /// <summary>
    /// Deleted or renamed by another program: the next save would silently recreate the file
    /// (or land in Save As on failure), so the editor must say so before that happens.
    /// </summary>
    [Fact]
    public void DecideOnDisk_ReportsAFileGoneFromTheDisk()
    {
        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("saved"));
        var known = File.GetLastWriteTimeUtc(FilePath);

        File.Delete(FilePath);
        Assert.Equal(ExternalChange.Decision.WarnMissing,
            ExternalChange.DecideOnDisk(FilePath, known, isModified: false));
        Assert.Equal(ExternalChange.Decision.WarnMissing,
            ExternalChange.DecideOnDisk(FilePath, known, isModified: true));

        // Renamed by another program is the same loss for this path.
        File.WriteAllText(FilePath, "saved");
        File.SetLastWriteTimeUtc(FilePath, known);
        File.Move(FilePath, Path.Combine(_directory, "renamed.md"));
        Assert.Equal(ExternalChange.Decision.WarnMissing,
            ExternalChange.DecideOnDisk(FilePath, known, isModified: false));
    }

    [Fact]
    public void DecideOnDisk_StaysQuietWhenNoVersionWasKnown()
    {
        // A path the editor never got a timestamp for holds nothing to lose: a file deleted
        // before it was ever opened must not produce a prompt.
        Assert.Equal(ExternalChange.Decision.Ignore,
            ExternalChange.DecideOnDisk(FilePath, knownWriteTimeUtc: null, isModified: true));
    }

    [Fact]
    public void Probe_TellsAMissingFileFromAnUnreadableOne()
    {
        Assert.Equal(ExternalChange.Presence.Missing, ExternalChange.Probe(FilePath).Kind);
        Assert.Equal(ExternalChange.Presence.Missing, ExternalChange.Probe(null).Kind);

        // A path that exists but cannot be opened as a file (here a directory) is not a
        // deletion: the bar must never announce a file that is still there.
        Assert.Equal(ExternalChange.Presence.Unreadable, ExternalChange.Probe(_directory).Kind);

        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("saved"));
        var probe = ExternalChange.Probe(FilePath);
        Assert.Equal(ExternalChange.Presence.Present, probe.Kind);
        Assert.Equal(File.GetLastWriteTimeUtc(FilePath), probe.WriteTimeUtc);
    }

    [Fact]
    public void DecideOnDisk_ReportsAnUnreadableFileAsSuch()
    {
        var known = DateTime.UtcNow;

        Assert.Equal(ExternalChange.Decision.WarnUnreadable,
            ExternalChange.DecideOnDisk(_directory, known, isModified: false));
        // Nothing was known of it: there is nothing to report either.
        Assert.Equal(ExternalChange.Decision.Ignore,
            ExternalChange.DecideOnDisk(_directory, knownWriteTimeUtc: null, isModified: false));
    }

    [Fact]
    public void IsSameText_MatchesTheEditorWhateverTheLineEndings()
    {
        // The TextBox holds one CR per break: a file that only differs by its line-ending
        // convention is the same text and must keep its undo history on reload.
        Assert.True(ExternalChange.IsSameText("a\r\nb", "a\rb"));
        Assert.True(ExternalChange.IsSameText("a\nb", "a\rb"));
        Assert.True(ExternalChange.IsSameText("a\rb", "a\rb"));
        Assert.True(ExternalChange.IsSameText("one line", "one line"));
        Assert.False(ExternalChange.IsSameText("a\r\nb", "a\rb "));
        Assert.False(ExternalChange.IsSameText("a\r\nb", "a\rc"));
        Assert.False(ExternalChange.IsSameText(null, "a"));
    }
}
