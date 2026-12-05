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
    private string TempPath => FilePath + SafeFileWriter.TempSuffix;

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
        Assert.False(File.Exists(TempPath));
    }

    [Fact]
    public void Write_ExistingFile_KeepsThePreviousVersionInTheBackup()
    {
        SafeFileWriter.Write(FilePath, Bytes("first"));

        SafeFileWriter.Write(FilePath, Bytes("second"));

        Assert.Equal("second", Text(File.ReadAllBytes(FilePath)));
        Assert.Equal("first", Text(File.ReadAllBytes(BackupPath)));
        Assert.False(File.Exists(TempPath));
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
    public void Write_WhenTheTemporaryFileCannotBeCreated_LeavesTheDocumentUntouched()
    {
        SafeFileWriter.Write(FilePath, Bytes("keep me"));
        // A directory where the temporary file belongs makes the write fail before the
        // destination is touched: the situation a full disk or a crash would produce.
        Directory.CreateDirectory(TempPath);

        // The failure kind (access denied, disk full…) is not the point: the document must
        // come out of a failed save byte for byte unchanged.
        Assert.NotNull(Record.Exception(() => SafeFileWriter.Write(FilePath, Bytes("lost"))));

        Assert.Equal("keep me", Text(File.ReadAllBytes(FilePath)));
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
            Assert.False(File.Exists(TempPath));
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
            Assert.False(File.Exists(TempPath));
        }
        finally
        {
            if (File.Exists(FilePath)) File.SetAttributes(FilePath, FileAttributes.Normal);
        }
    }
}
