using Skrib;

namespace Skrib.Tests;

/// <summary>
/// The draft is the only copy of edits that never reached the disk: these tests walk the whole
/// flow (write → read → offer → delete after save), pin the rule that a modified named file is
/// drafted too, and pin that a draft is only ever offered for the document it came from.
/// </summary>
public class DraftFileTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "skrib-draft-file-" + Guid.NewGuid().ToString("N"));

    private const string DocumentPath = @"C:\Users\Test\Documents\notes.md";
    private const string UpperDocumentPath = @"C:\USERS\TEST\DOCUMENTS\NOTES.MD";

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

    /// <summary>
    /// The text and its document live in the same file, written in one atomic rename: there is
    /// no window in which a crash could leave one half behind and pair them wrongly.
    /// </summary>
    [Fact]
    public void Write_KeepsTextAndOwnerInASingleFile()
    {
        DraftFile.Write(_directory, "texte", DocumentPath);

        Assert.Equal(new[] { DraftFile.FileName }, Directory.GetFiles(_directory).Select(Path.GetFileName));
        // The draft is one JSON object, not the raw text: the two halves travel together.
        string stored = File.ReadAllText(DraftFile.GetPath(_directory));
        Assert.Contains("texte", stored);
        Assert.Contains("notes.md", stored);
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
        Assert.True(DraftFile.ShouldWrite(typed, isModified: true));
        DraftFile.Write(_directory, typed, documentPath: null);
        Assert.True(File.Exists(DraftFile.GetPath(_directory)));
        // A successful draft write leaves no temporary file behind.
        Assert.False(File.Exists(DraftFile.GetPath(_directory) + SafeFileWriter.TempSuffix));

        // 2. Next launch: the editor is empty, so the draft is read back verbatim and offered.
        var draft = DraftFile.Read(_directory);
        Assert.NotNull(draft);
        Assert.Null(draft!.DocumentPath);
        Assert.Equal(typed, draft.Text);
        Assert.Equal(DraftFile.Offer.Untitled, DraftFile.DecideOffer(draft, string.Empty, documentPath: null));

        // 3. A draft identical to what is already displayed is not offered (nothing to recover).
        Assert.False(DraftFile.ShouldOffer(typed, typed));
        Assert.Equal(DraftFile.Offer.None, DraftFile.DecideOffer(draft, typed, documentPath: null));

        // 4. The restored text is saved: the draft is no longer needed and is removed.
        DraftFile.Delete(_directory);
        Assert.Null(DraftFile.Read(_directory));
        Assert.False(DraftFile.Exists(_directory));
        // Deleting an absent draft happens on every save: it must not throw.
        DraftFile.Delete(_directory);
        Assert.Null(DraftFile.Read(_directory));
    }

    /// <summary>
    /// The point of drafting a named file: a save writes the previous version to .bak, so the
    /// edits made since that save exist in no file at all until the crash-recovery draft.
    /// </summary>
    [Fact]
    public void FullFlow_ANamedDocumentIsDraftedAndOfferedWithItsName()
    {
        const string typed = "notes retouchées, jamais enregistrées";

        Assert.True(DraftFile.ShouldWrite(typed, isModified: true));
        DraftFile.Write(_directory, typed, DocumentPath);

        var draft = DraftFile.Read(_directory);
        Assert.Equal(DocumentPath, draft!.DocumentPath);
        Assert.Equal(typed, draft.Text);

        // Reopened in the same file: the work is offered under that file.
        Assert.Equal(DraftFile.Offer.Document,
            DraftFile.DecideOffer(draft, "contenu du disque", DocumentPath));
        // Same path with a different case: Windows names the same document.
        Assert.Equal(DraftFile.Offer.Document,
            DraftFile.DecideOffer(draft, "contenu du disque", UpperDocumentPath));
        // No document open at all (the file may have been deleted since): still offered,
        // otherwise the text would be stranded.
        Assert.Equal(DraftFile.Offer.Document,
            DraftFile.DecideOffer(draft, "contenu du disque", documentPath: null));
        // Another file is open: the draft waits for the launch that reopens its own file.
        Assert.Equal(DraftFile.Offer.None,
            DraftFile.DecideOffer(draft, "autre document", @"C:\Users\Test\Documents\other.md"));
    }

    [Fact]
    public void Write_ReplacesThePreviousDraftAndItsOwner()
    {
        DraftFile.Write(_directory, "first", DocumentPath);
        DraftFile.Write(_directory, "second", documentPath: null);

        var draft = DraftFile.Read(_directory);
        Assert.Equal("second", draft!.Text);
        Assert.Null(draft.DocumentPath);
    }

    [Fact]
    public void Read_IsNullWithoutADraft()
    {
        Assert.Null(DraftFile.Read(_directory));
        Assert.False(DraftFile.Exists(_directory));
    }

    /// <summary>
    /// A draft written by the version that only kept untitled notes is plain text, not JSON:
    /// it must read as an untitled draft, not as an unreadable one.
    /// </summary>
    [Fact]
    public void Read_TreatsALegacyDraftWithoutOwnerAsUntitled()
    {
        File.WriteAllText(DraftFile.GetPath(_directory), "ancien brouillon");

        var draft = DraftFile.Read(_directory);
        Assert.Equal("ancien brouillon", draft!.Text);
        Assert.Null(draft.DocumentPath);
    }

    [Fact]
    public void Read_RoundTripsTextThatLooksLikeJson()
    {
        const string jsonish = "{\"Path\": null, \"Text\": \"pas un brouillon\"}";
        DraftFile.Write(_directory, jsonish, DocumentPath);

        var draft = DraftFile.Read(_directory);
        Assert.Equal(jsonish, draft!.Text);
        Assert.Equal(DocumentPath, draft.DocumentPath);
    }

    [Theory]
    [InlineData("text", true, true)]
    [InlineData("text", false, false)] // nothing modified: nothing to recover
    [InlineData("", true, false)]      // nothing to recover
    [InlineData(null, true, false)]
    [InlineData(" ", true, true)]
    public void ShouldWrite_KeepsAnyModifiedDocument(string? text, bool isModified, bool expected)
    {
        Assert.Equal(expected, DraftFile.ShouldWrite(text, isModified));
        Assert.Equal(expected, DraftFile.ShouldKeep(text) && isModified);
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

    [Theory]
    [InlineData(null, null, true)]
    [InlineData("", "  ", true)]
    [InlineData(null, DocumentPath, false)]
    [InlineData(DocumentPath, DocumentPath, true)]
    [InlineData(DocumentPath, UpperDocumentPath, true)]
    [InlineData(DocumentPath, @"C:\Users\Test\Documents\other.md", false)]
    public void IsSameDocument_ComparesPathsAndTreatsNoPathAsTheUntitledNote(
        string? left, string? right, bool expected)
    {
        Assert.Equal(expected, DraftFile.IsSameDocument(left, right));
    }

    [Fact]
    public void DecideOffer_NothingToOfferWhenTheDraftIsEmpty()
    {
        var empty = new DraftFile.Entry(DocumentPath, "");
        Assert.Equal(DraftFile.Offer.None, DraftFile.DecideOffer(empty, "", DocumentPath));
        Assert.Equal(DraftFile.Offer.None, DraftFile.DecideOffer(null, "", DocumentPath));
    }

    [Fact]
    public void BelongsTo_FollowsTheDraftOwner()
    {
        DraftFile.Write(_directory, "text", DocumentPath);

        Assert.True(DraftFile.BelongsTo(_directory, DocumentPath));
        Assert.False(DraftFile.BelongsTo(_directory, @"C:\Users\Test\Documents\other.md"));

        // Discarding an untitled note's edits clears its draft, not another file's.
        DraftFile.Write(_directory, "untitled text", documentPath: null);
        Assert.True(DraftFile.BelongsTo(_directory, documentPath: null));
        Assert.False(DraftFile.BelongsTo(_directory, DocumentPath));

        DraftFile.Delete(_directory);
        Assert.False(DraftFile.BelongsTo(_directory, documentPath: null));
    }
}
