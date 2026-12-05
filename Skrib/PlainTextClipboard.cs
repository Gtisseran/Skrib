using System;

namespace Skrib;

/// <summary>
/// Rules for "Paste without formatting" (Ctrl+Shift+V): which clipboard flavor to take, so a
/// copy from a browser or Word lands as plain text instead of arriving with its font and
/// layout. Deliberately free of any WinUI dependency so the rule stays verifiable headlessly
/// (same contract as SearchHelper / TimeStamp).
/// </summary>
public static class PlainTextClipboard
{
    /// <summary>One clipboard flavor offered by the source application.</summary>
    public sealed record Flavor(string FormatId, string? Text);

    /// <summary>
    /// Plain text of the clipboard, or null when there is none to paste. The caller passes the
    /// formats in order of fidelity (UnicodeText — "StandardTextFormat" in WinUI — decodes
    /// accents and line feeds properly, Text is the legacy ANSI flavor). A flavor with nothing
    /// in it counts as no text and the next one is tried, never as a paste of nothing.
    /// </summary>
    public static string? PickPlainText(params Flavor?[] flavors)
    {
        foreach (var flavor in flavors)
        {
            if (string.IsNullOrEmpty(flavor?.Text)) continue;
            return flavor!.Text;
        }
        return null;
    }

    /// <summary>
    /// Clipboard text without the rich-text wrapper: a tab-separated paste from a table
    /// keeps its tabs, indentation and inner line breaks (they are content). Only the trailing
    /// breaks and spaces some sources append are dropped, since inserting them would move the
    /// caret onto a new line unasked.
    /// </summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        return text.TrimEnd('\r', '\n', ' ', '\t');
    }

    /// <summary>True when the clipboard text has something worth inserting.</summary>
    public static bool HasInsertableText(string? text)
    {
        return !string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(text!.Trim());
    }
}
