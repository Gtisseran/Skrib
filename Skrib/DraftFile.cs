using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Skrib;

/// <summary>
/// Keeps the text of the current document in a draft file while it is edited, so work that
/// never reached the disk is not lost to a crash or a forced close. The text and the document
/// it belongs to are written together in one file, in one atomic rename, so a crash can never
/// pair a text with the wrong document. A draft is only ever offered for the document it came
/// from, never mixed into another one. Deliberately free of any WinUI dependency so the rules
/// stay verifiable headlessly (same contract as BackupFile / SafeFileWriter).
/// </summary>
public static class DraftFile
{
    /// <summary>File name inside the app's local folder.</summary>
    public const string FileName = "draft.txt";

    /// <summary>What a draft found at startup has to say about the document now open.</summary>
    public enum Offer
    {
        /// <summary>Nothing to recover here: no draft, nothing new in it, or another document's.</summary>
        None,

        /// <summary>The draft belongs to the untitled note the editor holds.</summary>
        Untitled,

        /// <summary>The draft belongs to a file: name it in the prompt and restore under it.</summary>
        Document,
    }

    /// <summary>A draft and the document it came from (null path: an untitled note).</summary>
    public sealed record Entry(string? DocumentPath, string Text);

    /// <summary>What the file holds: one object, so both halves land on disk together.</summary>
    private sealed record Payload(string? Path, string Text);

    // Accents and line breaks stay readable in the draft instead of becoming \uXXXX escapes.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Path of the draft inside <paramref name="folder"/>.</summary>
    public static string GetPath(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            throw new ArgumentException("A folder is required.", nameof(folder));
        }
        return Path.Combine(folder, FileName);
    }

    /// <summary>
    /// Replaces the draft with <paramref name="text"/> and its owner through
    /// <see cref="SafeFileWriter"/>: the write is atomic, so an interrupted one leaves the
    /// previous draft intact and a torn file is impossible.
    /// </summary>
    public static void Write(string folder, string? text, string? documentPath)
    {
        string json = JsonSerializer.Serialize(new Payload(documentPath, text ?? string.Empty), JsonOptions);
        SafeFileWriter.Write(GetPath(folder), Encoding.UTF8.GetBytes(json));
    }

    /// <summary>True when a draft is on disk.</summary>
    public static bool Exists(string folder)
    {
        try
        {
            return File.Exists(GetPath(folder));
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>
    /// Draft and owner, or null when there is none (nothing edited yet, or the last save
    /// cleared it). A draft that cannot be read is reported as absent rather than thrown:
    /// restoring it is a convenience, it must never stop the app from starting. A draft written
    /// before the text and its owner shared a file is plain text: it reads as an untitled
    /// note's, which is what that version kept anyway.
    /// </summary>
    public static Entry? Read(string folder)
    {
        try
        {
            string path = GetPath(folder);
            if (!File.Exists(path)) return null;
            string raw = File.ReadAllText(path, Encoding.UTF8);
            try
            {
                var payload = JsonSerializer.Deserialize<Payload>(raw, JsonOptions);
                if (payload?.Text is not null) return new Entry(payload.Path, payload.Text);
            }
            catch (JsonException)
            {
            }
            return new Entry(null, raw);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Removes the draft; a missing one is not an error.</summary>
    public static void Delete(string folder)
    {
        try
        {
            string path = GetPath(folder);
            if (File.Exists(path)) File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>
    /// True when <paramref name="text"/> is worth keeping as a draft: an empty document has
    /// nothing to recover, and writing it would keep offering an empty draft at startup.
    /// </summary>
    public static bool ShouldKeep(string? text)
    {
        return !string.IsNullOrEmpty(text);
    }

    /// <summary>
    /// True when the editor holds work the draft should record: a non-empty document with
    /// unsaved changes, whether or not it already has a file. A saved document's .bak only
    /// holds the last saved version, so the edits made since then exist nowhere else.
    /// </summary>
    public static bool ShouldWrite(string? text, bool isModified)
    {
        return isModified && ShouldKeep(text);
    }

    /// <summary>
    /// Whether a draft found at startup is worth offering: it must hold something, and it
    /// must differ from what the editor already shows (otherwise there is nothing to recover).
    /// </summary>
    public static bool ShouldOffer(string? draft, string? editorText)
    {
        return ShouldKeep(draft) && !string.Equals(draft, editorText, StringComparison.Ordinal);
    }

    /// <summary>
    /// Whether two document paths name the same document; no path at all is the untitled note.
    /// Windows paths compare case-insensitively.
    /// </summary>
    public static bool IsSameDocument(string? left, string? right)
    {
        bool leftEmpty = string.IsNullOrWhiteSpace(left);
        bool rightEmpty = string.IsNullOrWhiteSpace(right);
        if (leftEmpty || rightEmpty) return leftEmpty && rightEmpty;
        return string.Equals(left!.Trim(), right!.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// What the startup prompt must do with <paramref name="draft"/> given the document the
    /// editor holds. A draft of another file is never mixed into it: it stays on disk, to be
    /// offered by the launch that reopens that file. With no document open, the draft is
    /// offered even when it belongs to a file (which may have been deleted since), so the text
    /// is not stranded.
    /// </summary>
    public static Offer DecideOffer(Entry? draft, string? editorText, string? documentPath)
    {
        if (draft is null || !ShouldOffer(draft.Text, editorText)) return Offer.None;
        if (!string.IsNullOrWhiteSpace(documentPath))
        {
            return IsSameDocument(draft.DocumentPath, documentPath) ? Offer.Document : Offer.None;
        }
        return string.IsNullOrWhiteSpace(draft.DocumentPath) ? Offer.Untitled : Offer.Document;
    }

    /// <summary>
    /// True when the draft on disk belongs to <paramref name="documentPath"/> — used to know
    /// whether discarding the current document's edits also discards that draft.
    /// </summary>
    public static bool BelongsTo(string folder, string? documentPath)
    {
        var draft = Read(folder);
        return draft is not null && IsSameDocument(draft.DocumentPath, documentPath);
    }
}
