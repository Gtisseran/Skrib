using Skrib;

namespace Skrib.Tests;

/// <summary>
/// Guards the redirect handoff: a path dropped by a second process must reach the running
/// instance exactly once, and a leftover must never open a document on a later activation.
/// </summary>
public class LaunchHandoffTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"skrib-handoff-{Guid.NewGuid():N}.txt");

    public void Dispose()
    {
        try { File.Delete(_file); } catch (IOException) { }
    }

    [Fact]
    public void Take_ReturnsTheDroppedPathAndConsumesIt()
    {
        LaunchHandoff.Write(@"C:\a\notes.md", _file);

        Assert.Equal(@"C:\a\notes.md", LaunchHandoff.Take(_file));
        // Consumed: a second activation must not reopen the same document.
        Assert.Null(LaunchHandoff.Take(_file));
        Assert.False(File.Exists(_file));
    }

    [Fact]
    public void Take_IgnoresAStaleEntry()
    {
        var dropped = DateTimeOffset.UtcNow;
        LaunchHandoff.Write(@"C:\a\notes.md", _file, dropped);

        // 31 seconds later the redirect is long over: the file is a leftover.
        var later = dropped.AddSeconds(LaunchHandoff.MaxAgeSeconds + 1);
        Assert.Null(LaunchHandoff.Take(_file, later));
        Assert.False(File.Exists(_file));
    }

    [Fact]
    public void Take_AcceptsAnEntryAtTheAgeLimit()
    {
        var dropped = DateTimeOffset.UtcNow;
        LaunchHandoff.Write(@"C:\a\notes.md", _file, dropped);

        Assert.Equal(@"C:\a\notes.md",
            LaunchHandoff.Take(_file, dropped.AddSeconds(LaunchHandoff.MaxAgeSeconds)));
    }

    [Fact]
    public void Take_HandlesMissingAndMalformedFiles()
    {
        Assert.Null(LaunchHandoff.Take(_file));

        File.WriteAllText(_file, "garbage");
        Assert.Null(LaunchHandoff.Take(_file));
        Assert.False(File.Exists(_file));

        File.WriteAllText(_file, "not-a-stamp\nC:\\a\\notes.md");
        Assert.Null(LaunchHandoff.Take(_file));
    }

    [Fact]
    public void Write_IgnoresAnEmptyPath()
    {
        LaunchHandoff.Write(string.Empty, _file);

        Assert.False(File.Exists(_file));
    }
}
