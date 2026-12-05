using System.Text;
using Skrib;

namespace Skrib.Tests;

/// <summary>
/// The restore command reads the file listed here, while the save command writes the one
/// SafeFileWriter derives: these tests keep the two ends on the same path.
/// </summary>
public class BackupFileTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "skrib-backup-file-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_directory, "notes.md");

    public BackupFileTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try { Directory.Delete(_directory, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void GetPath_AppendsTheSuffixNextToTheDocument()
    {
        Assert.Equal(FilePath + ".bak", BackupFile.GetPath(FilePath));
        // The suffix the writer uses and the one the restore command looks for are the same.
        Assert.Equal(SafeFileWriter.BackupExtension, BackupFile.Extension);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void GetPath_RejectsAnEmptyPath(string documentPath)
    {
        Assert.Throws<ArgumentException>(() => BackupFile.GetPath(documentPath));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Exists_IsFalseWithoutADocumentPath(string? documentPath)
    {
        // An untitled document has no backup: the command must not throw on it.
        Assert.False(BackupFile.Exists(documentPath));
    }

    [Fact]
    public void Exists_TracksTheBackupARealSaveWrites()
    {
        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("first"));
        Assert.False(BackupFile.Exists(FilePath));

        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("second"));

        // The restore command finds its source exactly where the save put it.
        Assert.True(BackupFile.Exists(FilePath));
        string backupPath = BackupFile.GetPath(FilePath);
        Assert.Equal("first", File.ReadAllText(backupPath));
    }
}
