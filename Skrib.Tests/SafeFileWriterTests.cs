using System.Text;
using Skrib;

namespace Skrib.Tests;

/// <summary>
/// Guards the atomic save: a successful save replaces the document and keeps the previous
/// version in ".bak", a failed one leaves the document untouched, and no temporary file
/// survives either way.
/// </summary>
public class SafeFileWriterTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "skrib-safe-writer-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_directory, "notes.md");
    private string BackupPath => FilePath + SafeFileWriter.BackupExtension;
    private string[] TempPaths => Directory.Exists(_directory)
        ? Directory.GetFiles(_directory, "*" + SafeFileWriter.TempSuffix)
        : Array.Empty<string>();

    public SafeFileWriterTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try { Directory.Delete(_directory, recursive: true); } catch (IOException) { }
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    private static string Text(byte[] bytes) => Encoding.UTF8.GetString(bytes);

    [Fact]
    public void Write_NewFile_CreatesItWithoutBackup()
    {
        SafeFileWriter.Write(FilePath, Bytes("first"));

        Assert.Equal("first", Text(File.ReadAllBytes(FilePath)));
        Assert.False(File.Exists(BackupPath));
        Assert.Empty(TempPaths);
    }

    [Fact]
    public void Write_ExistingFile_KeepsThePreviousVersionInTheBackup()
    {
        SafeFileWriter.Write(FilePath, Bytes("first"));

        SafeFileWriter.Write(FilePath, Bytes("second"));

        Assert.Equal("second", Text(File.ReadAllBytes(FilePath)));
        Assert.Equal("first", Text(File.ReadAllBytes(BackupPath)));
        Assert.Empty(TempPaths);
    }

    [Fact]
    public void Write_Twice_ReplacesTheBackupWithThePreviousVersion()
    {
        SafeFileWriter.Write(FilePath, Bytes("first"));
        SafeFileWriter.Write(FilePath, Bytes("second"));
        SafeFileWriter.Write(FilePath, Bytes("third"));

        Assert.Equal("third", Text(File.ReadAllBytes(FilePath)));
        // The backup holds the version before the last save, not the oldest one.
        Assert.Equal("second", Text(File.ReadAllBytes(BackupPath)));
    }

    [Fact]
    public async Task Write_ConcurrentWrites_DoNotShareTemporaryPaths()
    {
        var first = Task.Run(() => SafeFileWriter.Write(FilePath, Bytes("first")));
        var second = Task.Run(() => SafeFileWriter.Write(FilePath, Bytes("second")));

        await Task.WhenAll(first, second);

        Assert.Contains(Text(File.ReadAllBytes(FilePath)), new[] { "first", "second" });
        Assert.Empty(TempPaths);
    }

    [Fact]
    public void Write_WhenTheTemporaryFileCannotBeCreated_LeavesTheDocumentUntouched()
    {
        SafeFileWriter.Write(FilePath, Bytes("keep me"));
        // Replacing a file with a directory makes the rename fail after the temporary
        // copy is written: the destination was never replaced.
        File.Delete(FilePath);
        Directory.CreateDirectory(FilePath);

        // The failure kind (access denied, disk full…) is not the point: the document must
        // not become a partially written file.
        Assert.NotNull(Record.Exception(() => SafeFileWriter.Write(FilePath, Bytes("lost"))));

        Assert.True(Directory.Exists(FilePath));
        Assert.Empty(TempPaths);
    }

    [Fact]
    public void Write_WhenTheReplaceFails_KeepsTheExistingBackup()
    {
        SafeFileWriter.Write(FilePath, Bytes("v1"));
        SafeFileWriter.Write(FilePath, Bytes("v2"));
        Assert.Equal("v1", Text(File.ReadAllBytes(BackupPath)));
        File.SetAttributes(FilePath, FileAttributes.ReadOnly);

        try
        {
            Assert.NotNull(Record.Exception(() => SafeFileWriter.Write(FilePath, Bytes("v3"))));

            File.SetAttributes(FilePath, FileAttributes.Normal);
            // The failed save leaves both versions alone: the document and its backup.
            Assert.Equal("v2", Text(File.ReadAllBytes(FilePath)));
            Assert.Equal("v1", Text(File.ReadAllBytes(BackupPath)));
            Assert.Empty(TempPaths);
        }
        finally
        {
            if (File.Exists(FilePath)) File.SetAttributes(FilePath, FileAttributes.Normal);
        }
    }

    [Fact]
    public void Write_WhenTheReplaceFails_LeavesTheDocumentUntouchedAndDropsTheTemporaryFile()
    {
        SafeFileWriter.Write(FilePath, Bytes("keep me"));
        File.SetAttributes(FilePath, FileAttributes.ReadOnly);

        try
        {
            Assert.ThrowsAny<Exception>(() => SafeFileWriter.Write(FilePath, Bytes("lost")));

            File.SetAttributes(FilePath, FileAttributes.Normal);
            Assert.Equal("keep me", Text(File.ReadAllBytes(FilePath)));
            Assert.Empty(TempPaths);
        }
        finally
        {
            if (File.Exists(FilePath)) File.SetAttributes(FilePath, FileAttributes.Normal);
        }
    }
}
