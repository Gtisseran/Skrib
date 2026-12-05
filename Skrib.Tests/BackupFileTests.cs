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
    public void IsNewerThanDocument_TrueOnlyWhenTheBackupIsTheLaterFile()
    {
        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("first"));
        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("second"));

        // ReplaceFile gives the document the time of the save, so the document wins.
        File.SetLastWriteTimeUtc(FilePath, new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(BackupFile.GetPath(FilePath), new DateTime(2026, 1, 1, 11, 0, 0, DateTimeKind.Utc));
        Assert.False(BackupFile.IsNewerThanDocument(FilePath));

        // Backup written after the document: its content is work the document never got.
        File.SetLastWriteTimeUtc(BackupFile.GetPath(FilePath), new DateTime(2026, 1, 1, 13, 0, 0, DateTimeKind.Utc));
        Assert.True(BackupFile.IsNewerThanDocument(FilePath));
    }

    [Fact]
    public void IsNewerThanDocument_IsFalseAfterASave_GivingNoStartupPrompt()
    {
        // The ordinary open path: SafeFileWriter dates the document at the save, so a launch
        // that opens it afterwards must not offer the backup of the version just replaced.
        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("original"));
        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("replaced"));
        File.SetLastWriteTimeUtc(FilePath, new DateTime(2026, 1, 1, 11, 0, 0, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(BackupFile.GetPath(FilePath), new DateTime(2026, 1, 1, 10, 59, 0, DateTimeKind.Utc));

        Assert.False(BackupFile.IsNewerThanDocument(FilePath));
    }

    [Fact]
    public void IsNewerThanDocument_IsFalseWithoutABackupOrAPath()
    {
        SafeFileWriter.Write(FilePath, Encoding.UTF8.GetBytes("only"));

        Assert.False(BackupFile.IsNewerThanDocument(FilePath));
        Assert.False(BackupFile.IsNewerThanDocument(null));
        Assert.False(BackupFile.IsNewerThanDocument(Path.Combine(_directory, "moved-away.md")));
    }

    [Fact]
    public void Describe_NamesTheBackupWithItsLocalTimestamp()
    {
        var culture = new System.Globalization.CultureInfo("fr-FR");
        var when = new DateTime(2026, 1, 2, 14, 30, 0);

        Assert.Equal("notes.md.bak - " + when.ToString("g", culture), BackupFile.Describe(FilePath, when, culture));
        Assert.Equal(when.ToString("g", culture), BackupFile.Describe(null, when, culture));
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
