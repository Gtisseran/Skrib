using Skrib;

namespace Skrib.Tests;

/// <summary>
/// The draft is the only copy of a document that never reached the disk: these tests walk
/// the whole flow (write → read → offer → delete after save) and pin the rule that keeps a
/// saved document from being drafted at all.
/// </summary>
public class DraftFileTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "skrib-draft-file-" + Guid.NewGuid().ToString("N"));

    public DraftFileTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try { Directory.Delete(_directory, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void GetPath_PutsTheDraftInTheFolder()
    {
        Assert.Equal(Path.Combine(_directory, DraftFile.FileName), DraftFile.GetPath(_directory));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void GetPath_RejectsAnEmptyFolder(string folder)
    {
        Assert.Throws<ArgumentException>(() => DraftFile.GetPath(folder));
    }

    /// <summary>
    /// The complete flow, as the app runs it: an untitled document is modified, its text is
    /// written on an idle tick, read back at the next launch and offered, then cleared once
    /// the restored document is saved. Every step is asserted on the real file.
    /// </summary>
    [Fact]
    public void FullFlow_WriteReadOfferThenDeleteAfterSave()
    {
        const string typed = "Idée 1\r\nIdée 2\r\nAccentué : éàù";

        // 1. The editor holds an untitled, modified document: the draft must be written.
        Assert.True(DraftFile.ShouldWrite(typed, hasDocumentPath: false, isModified: true));
        DraftFile.Write(_directory, typed);
        Assert.True(File.Exists(DraftFile.GetPath(_directory)));
        // A successful draft write leaves no temporary file behind.
        Assert.False(File.Exists(DraftFile.GetPath(_directory) + SafeFileWriter.TempSuffix));

        // 2. Next launch: the editor is empty, so the draft is read back verbatim and offered.
        Assert.Equal(typed, DraftFile.Read(_directory));
        Assert.True(DraftFile.ShouldOffer(DraftFile.Read(_directory), editorText: string.Empty));

        // 3. A draft identical to what is already displayed is not offered (nothing to recover).
        Assert.False(DraftFile.ShouldOffer(typed, typed));

        // 4. The restored text is saved: the draft is no longer needed and is removed.
        DraftFile.Delete(_directory);
        Assert.Null(DraftFile.Read(_directory));
        // Deleting an absent draft happens on every save: it must not throw.
        DraftFile.Delete(_directory);
        Assert.Null(DraftFile.Read(_directory));
    }

    [Fact]
    public void Write_ReplacesThePreviousDraft()
    {
        DraftFile.Write(_directory, "first");
        DraftFile.Write(_directory, "second");

        Assert.Equal("second", DraftFile.Read(_directory));
    }

    [Fact]
    public void Read_IsNullWithoutADraft()
    {
        Assert.Null(DraftFile.Read(_directory));
    }

    [Theory]
    [InlineData("text", true, true, false)]  // saved document: its file already holds the work
    [InlineData("text", false, false, false)] // nothing modified
    [InlineData("", false, true, false)]      // nothing to recover
    [InlineData(null, false, true, false)]
    [InlineData(" ", false, true, true)]
    [InlineData("text", false, true, true)]   // untitled and modified: the only copy
    public void ShouldWrite_KeepsDraftsForUntitledModifiedDocumentsOnly(
        string? text, bool hasDocumentPath, bool isModified, bool expected)
    {
        Assert.Equal(expected, DraftFile.ShouldWrite(text, hasDocumentPath, isModified));
        // Anything a draft would keep must also survive the empty check on its own.
        Assert.Equal(expected, DraftFile.ShouldKeep(text) && !hasDocumentPath && isModified);
    }

    [Theory]
    [InlineData(null, "", false)]
    [InlineData("", "", false)]
    [InlineData("draft", "draft", false)]
    [InlineData("draft", "other", true)]
    [InlineData("draft", null, true)]
    public void ShouldOffer_OnlyWhenTheDraftDiffersFromTheEditor(string? draft, string? editorText, bool expected)
    {
        Assert.Equal(expected, DraftFile.ShouldOffer(draft, editorText));
    }
}
