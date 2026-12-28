using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Skrib;

/// <summary>
/// A command offered by the command palette. TitleId and CategoryId are UiStrings ids,
/// so the palette follows the active language without keeping strings of its own.
/// </summary>
public sealed record CommandPaletteCommand(
    string Id,
    string TitleId,
    string CategoryId,
    string Glyph,
    string Shortcut,
    string Keywords);

/// <summary>
/// A command resolved for display: localized title and category, ready to filter and show.
/// Public (with public properties) so the ListView DataTemplates can bind to it.
/// </summary>
public sealed record CommandPaletteItem(
    string Id,
    string Title,
    string Category,
    string Glyph,
    string Shortcut,
    string Keywords)
{
    /// <summary>Name announced by a screen reader: the title, then the shortcut when one exists.</summary>
    public string AutomationName => string.IsNullOrEmpty(Shortcut) ? Title : Title + ", " + Shortcut;
}

/// <summary>One category section in the palette results. Public for the grouped ListView binding.</summary>
public sealed class CommandPaletteGroup : List<CommandPaletteItem>
{
    public CommandPaletteGroup(string key, IEnumerable<CommandPaletteItem> items) : base(items)
    {
        Key = key;
    }

    public string Key { get; }

    // The grouped ListView names each UIA group after the item's ToString(): return the
    // localized category so Narrator announces "File", "Edit"... and not the type name.
    public override string ToString() => Key;
}

/// <summary>
/// The command palette logic that does not need WinUI: the command catalog, the
/// accent- and case-insensitive filter and the category grouping. Deliberately free of
/// any WinUI dependency so the rules stay verifiable headlessly.
/// </summary>
public static class CommandPaletteModel
{
    /// <summary>
    /// The palette catalog in display order. The shortcuts shown here mirror the menu
    /// accelerators in MainWindow.xaml; commands without a shortcut use an empty string.
    /// Keywords carry common synonyms (French and English) to widen the search.
    /// </summary>
    public static readonly IReadOnlyList<CommandPaletteCommand> Catalog = new[]
    {
        // File
        new CommandPaletteCommand("new", "palette.command.new", "palette.category.file", "\uE8A5", "Ctrl+N", "nouveau new document fichier file onglet tab"),
        new CommandPaletteCommand("open", "palette.command.open", "palette.category.file", "\uED25", "Ctrl+O", "ouvrir open fichier file"),
        new CommandPaletteCommand("save", "menu.save", "palette.category.file", "\uE74E", "Ctrl+S", "enregistrer save"),
        new CommandPaletteCommand("saveAs", "menu.saveAs", "palette.category.file", "\uE792", "Ctrl+Shift+S", "enregistrer save as sous"),
        // Edit
        new CommandPaletteCommand("undo", "menu.undo", "palette.category.edit", "\uE7A7", "Ctrl+Z", "annuler undo"),
        new CommandPaletteCommand("redo", "menu.redo", "palette.category.edit", "\uE7A6", "Ctrl+Y", "retablir redo"),
        new CommandPaletteCommand("find", "menu.search", "palette.category.edit", "\uE721", "Ctrl+F", "rechercher find"),
        new CommandPaletteCommand("replace", "menu.replace", "palette.category.edit", "\uE8AB", "Ctrl+H", "remplacer replace"),
        // View
        new CommandPaletteCommand("wordWrap", "palette.command.wordWrap.on", "palette.category.view", "\uE751", "", "retour ligne word wrap"),
        new CommandPaletteCommand("preview", "palette.command.preview.on", "palette.category.view", "\uE890", "Ctrl+Shift+M", "apercu preview markdown"),
        new CommandPaletteCommand("zoomIn", "menu.zoomIn", "palette.category.view", "\uE8A3", "Ctrl++", "zoom avant agrandir"),
        new CommandPaletteCommand("zoomOut", "menu.zoomOut", "palette.category.view", "\uE71F", "Ctrl+-", "zoom arriere reduire"),
        new CommandPaletteCommand("zoomReset", "menu.zoomReset", "palette.category.view", "\uE71E", "Ctrl+0", "zoom taille defaut reinitialiser"),
        // Application
        new CommandPaletteCommand("themeLight", "palette.command.theme.light", "palette.category.app", "\uE706", "", "theme clair light"),
        new CommandPaletteCommand("themeDark", "palette.command.theme.dark", "palette.category.app", "\uE708", "", "theme sombre dark"),
        new CommandPaletteCommand("themeSystem", "settings.theme.system", "palette.category.app", "\uE770", "", "theme systeme system"),
        new CommandPaletteCommand("settings", "settings.title", "palette.category.app", "\uE713", "", "parametres settings"),
    };

    /// <summary>
    /// Lowercases and strips diacritics (é → e, ç → c, ü → u) so a query matches a command
    /// with or without accents, and in any letter case.
    /// </summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        string decomposed = text.Normalize(NormalizationForm.FormD);
        var normalized = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            normalized.Append(char.ToLowerInvariant(c));
        }
        return normalized.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>
    /// Resolves the localized titles and categories of the given commands. translate maps
    /// a UiStrings id to its translation in the active language.
    /// </summary>
    public static List<CommandPaletteItem> BuildItems(
        IEnumerable<CommandPaletteCommand> commands, Func<string, string> translate)
    {
        return commands.Select(command => new CommandPaletteItem(
            command.Id,
            translate(command.TitleId),
            translate(command.CategoryId),
            command.Glyph,
            command.Shortcut,
            command.Keywords)).ToList();
    }

    /// <summary>
    /// Returns the items matching the query, in their original order. An empty query
    /// returns every item; every word of the query must appear in the title, category,
    /// shortcut or keywords.
    /// </summary>
    public static List<CommandPaletteItem> Filter(IEnumerable<CommandPaletteItem> items, string? query)
    {
        string[] tokens = Normalize(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return tokens.Length == 0
            ? items.ToList()
            : items.Where(item => Matches(item, tokens)).ToList();
    }

    private static bool Matches(CommandPaletteItem item, string[] tokens)
    {
        string haystack = Normalize(item.Title + " " + item.Category + " " + item.Keywords);
        string shortcut = Normalize(item.Shortcut);
        foreach (string token in tokens)
        {
            if (haystack.Contains(token, StringComparison.Ordinal)) continue;
            if (ShortcutHasToken(shortcut, token)) continue;
            return false;
        }
        return true;
    }

    // A shortcut only matches a whole key or a whole combo, never inside another combo:
    // "ctrl+s" matches Ctrl+S, not Ctrl+Shift+S, while "ctrl" and "shift" match both.
    private static bool ShortcutHasToken(string shortcut, string token)
    {
        return shortcut.Length > 0
            && (shortcut == token
                || shortcut.StartsWith(token + "+", StringComparison.Ordinal)
                || shortcut.Split('+').Contains(token));
    }

    /// <summary>
    /// Groups items by category, keeping the order in which categories and items first
    /// appear (the catalog order).
    /// </summary>
    public static List<CommandPaletteGroup> Group(IEnumerable<CommandPaletteItem> items)
    {
        // Enumerable.GroupBy keeps the order in which categories first appear.
        return items.GroupBy(item => item.Category)
            .Select(group => new CommandPaletteGroup(group.Key, group))
            .ToList();
    }
}
