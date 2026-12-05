using Skrib;

namespace Skrib.Tests;

/// <summary>
/// Guards the "Skrib.exe notes.md" path: only supported documents are accepted, options are
/// ignored, and a quoted path with spaces stays a single argument.
/// </summary>
public class CommandLineHelperTests
{
    [Fact]
    public void Split_KeepsQuotedPathsTogether()
    {
        var arguments = CommandLineHelper.Split("\"C:\\Mes notes\\a.md\" -v");

        Assert.Equal(2, arguments.Count);
        Assert.Equal(@"C:\Mes notes\a.md", arguments[0]);
        Assert.Equal("-v", arguments[1]);
    }

    [Fact]
    public void Split_HandlesEmptyInput()
    {
        Assert.Empty(CommandLineHelper.Split(null));
        Assert.Empty(CommandLineHelper.Split(string.Empty));
        Assert.Empty(CommandLineHelper.Split("   "));
    }

    [Fact]
    public void FindFilePath_ReturnsTheFirstSupportedDocument()
    {
        Assert.Equal(@"C:\a\notes.md",
            CommandLineHelper.FindFilePath(new[] { @"C:\a\notes.md" }));
        Assert.Equal(@"C:\a\note.txt",
            CommandLineHelper.FindFilePath(new[] { "-v", @"C:\a\note.txt", @"C:\b\other.md" }));
    }

    [Fact]
    public void FindFilePath_SkipsOptionsAndUnsupportedFiles()
    {
        // Options and non-document files must never be opened as the note.
        Assert.Null(CommandLineHelper.FindFilePath(new[] { "-v", "--help" }));
        Assert.Null(CommandLineHelper.FindFilePath(new[] { "/?", @"C:\a\photo.png" }));
        Assert.Null(CommandLineHelper.FindFilePath(Array.Empty<string>()));
        Assert.Null(CommandLineHelper.FindFilePath(null));
        // The .md after the image is still found: skipping stops at the first match only.
        Assert.Equal(@"C:\a\doc.md",
            CommandLineHelper.FindFilePath(new[] { @"C:\a\photo.png", @"C:\a\doc.md" }));
    }

    [Fact]
    public void FindFilePath_KeepsPathsWithSpacesIntact()
    {
        var arguments = CommandLineHelper.Split("\"C:\\Mes notes\\a.md\"");

        Assert.Equal(@"C:\Mes notes\a.md", CommandLineHelper.FindFilePath(arguments));
    }

    [Fact]
    public void ToAbsolutePath_ResolvesAgainstTheCurrentDirectory()
    {
        string expected = Path.Combine(Directory.GetCurrentDirectory(), "notes.md");

        Assert.Equal(expected, CommandLineHelper.ToAbsolutePath("notes.md"));
        // An absolute path is returned unchanged.
        Assert.Equal(@"C:\a\notes.md", CommandLineHelper.ToAbsolutePath(@"C:\a\notes.md"));
    }

    [Fact]
    public void ToAbsolutePath_RejectsEmptyAndInvalidInput()
    {
        Assert.Null(CommandLineHelper.ToAbsolutePath(null));
        Assert.Null(CommandLineHelper.ToAbsolutePath(string.Empty));
        // An invalid character makes GetFullPath throw: the caller must get null, not a crash.
        Assert.Null(CommandLineHelper.ToAbsolutePath("bad\0name.md"));
    }

    [Fact]
    public void IsSupportedPath_MatchesTextDocumentsCaseInsensitively()
    {
        Assert.True(CommandLineHelper.IsSupportedPath(@"C:\a\note.txt"));
        Assert.True(CommandLineHelper.IsSupportedPath(@"C:\a\readme.MD"));
        Assert.False(CommandLineHelper.IsSupportedPath(@"C:\a\photo.png"));
        Assert.False(CommandLineHelper.IsSupportedPath("notes"));
        Assert.False(CommandLineHelper.IsSupportedPath(null));
        Assert.False(CommandLineHelper.IsSupportedPath(string.Empty));
    }
}
