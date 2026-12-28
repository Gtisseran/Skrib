namespace Skrib.Tests;

public class CommandPaletteModelTests
{
    private static List<CommandPaletteItem> FrenchItems() =>
        CommandPaletteModel.BuildItems(CommandPaletteModel.Catalog, id => UiStrings.Get("fr", id));

    [Fact]
    public void Normalize_StripsAccentsAndCase()
    {
        Assert.Equal("apercu", CommandPaletteModel.Normalize("Aperçu"));
        Assert.Equal("retablir", CommandPaletteModel.Normalize("RÉTABLIR"));
        Assert.Equal("theme", CommandPaletteModel.Normalize("Thème"));
        Assert.Equal("", CommandPaletteModel.Normalize(null));
    }

    [Fact]
    public void Filter_EmptyQuery_ReturnsEveryCommandInCatalogOrder()
    {
        var items = FrenchItems();
        var result = CommandPaletteModel.Filter(items, "   ");

        Assert.Equal(items.Select(i => i.Id), result.Select(i => i.Id));
    }

    [Fact]
    public void Filter_IgnoresCaseAndAccents()
    {
        var items = FrenchItems();

        Assert.Contains(CommandPaletteModel.Filter(items, "APERCU"), i => i.Id == "preview");
        Assert.Contains(CommandPaletteModel.Filter(items, "aperçu"), i => i.Id == "preview");
        Assert.Contains(CommandPaletteModel.Filter(items, "RETABLIR"), i => i.Id == "redo");
        Assert.Contains(CommandPaletteModel.Filter(items, "theme sombre"), i => i.Id == "themeDark");
        Assert.Contains(CommandPaletteModel.Filter(items, "parametres"), i => i.Id == "settings");
        Assert.Contains(CommandPaletteModel.Filter(items, "enregistrer"), i => i.Id == "save");
        Assert.Contains(CommandPaletteModel.Filter(items, "enregistrer"), i => i.Id == "saveAs");
    }

    [Fact]
    public void Filter_MatchesShortcutText()
    {
        var items = FrenchItems();

        var saveResults = CommandPaletteModel.Filter(items, "ctrl+s");
        Assert.Contains(saveResults, i => i.Id == "save");
        Assert.DoesNotContain(saveResults, i => i.Id == "saveAs");

        var shiftResults = CommandPaletteModel.Filter(items, "ctrl+shift");
        Assert.Contains(shiftResults, i => i.Id == "saveAs");
        Assert.Contains(shiftResults, i => i.Id == "preview");
    }

    [Fact]
    public void Filter_NoMatch_ReturnsEmpty()
    {
        var items = FrenchItems();
        Assert.Empty(CommandPaletteModel.Filter(items, "zzzz introuvable"));
    }

    [Fact]
    public void Group_KeepsCatalogCategoryOrder()
    {
        var groups = CommandPaletteModel.Group(FrenchItems());

        Assert.Equal(new[]
        {
            UiStrings.Get("fr", "palette.category.file"),
            UiStrings.Get("fr", "palette.category.edit"),
            UiStrings.Get("fr", "palette.category.view"),
            UiStrings.Get("fr", "palette.category.app"),
        }, groups.Select(g => g.Key));
        Assert.All(groups, g => Assert.All(g, i => Assert.Equal(UiStrings.Get("fr", g.Key), i.Category)));
        // The grouped ListView names its UIA groups from ToString(): it must be the category.
        Assert.All(groups, g => Assert.Equal(g.Key, g.ToString()));
        Assert.Equal(CommandPaletteModel.Catalog.Count, groups.Sum(g => g.Count));
    }

    [Fact]
    public void Group_OnEmptyList_ReturnsNoGroup()
    {
        Assert.Empty(CommandPaletteModel.Group(Array.Empty<CommandPaletteItem>()));
    }

    [Fact]
    public void Catalog_CoversTheRequiredCommands()
    {
        var ids = CommandPaletteModel.Catalog.Select(c => c.Id).ToHashSet();

        foreach (string required in new[]
        {
            "new", "open", "save", "saveAs", "undo", "redo", "find", "replace",
            "wordWrap", "preview", "zoomIn", "zoomOut", "zoomReset",
            "themeLight", "themeDark", "themeSystem", "settings",
        })
        {
            Assert.Contains(required, ids);
        }

        var byId = CommandPaletteModel.Catalog.ToDictionary(c => c.Id);
        Assert.Equal("Ctrl+N", byId["new"].Shortcut);
        Assert.Equal("Ctrl+O", byId["open"].Shortcut);
        Assert.Equal("Ctrl+S", byId["save"].Shortcut);
        Assert.Equal("Ctrl+Shift+S", byId["saveAs"].Shortcut);
        Assert.Equal("Ctrl+Z", byId["undo"].Shortcut);
        Assert.Equal("Ctrl+Y", byId["redo"].Shortcut);
        Assert.Equal("Ctrl+F", byId["find"].Shortcut);
        Assert.Equal("Ctrl+H", byId["replace"].Shortcut);
        Assert.Equal("Ctrl+Shift+M", byId["preview"].Shortcut);
        Assert.Equal("", byId["wordWrap"].Shortcut);
        Assert.Equal("", byId["settings"].Shortcut);
    }

    [Fact]
    public void Catalog_EveryStringIdExistsInUiStrings()
    {
        var known = UiStrings.All.Select(e => e.Id).ToHashSet();
        var problems = new List<string>();
        foreach (var command in CommandPaletteModel.Catalog)
        {
            if (!known.Contains(command.TitleId)) problems.Add($"{command.Id}: {command.TitleId}");
            if (!known.Contains(command.CategoryId)) problems.Add($"{command.Id}: {command.CategoryId}");
        }
        Assert.True(problems.Count == 0, "Ids absents de la table UiStrings : " + string.Join(", ", problems));

        // The toggle titles swapped in by MainWindow at open time must exist too.
        foreach (string id in new[]
        {
            "palette.command.wordWrap.on", "palette.command.wordWrap.off",
            "palette.command.preview.on", "palette.command.preview.off",
        })
        {
            Assert.Contains(id, known);
        }
    }

    [Fact]
    public void BuildItems_ResolvesLocalizedTitleAndAutomationName()
    {
        var items = CommandPaletteModel.BuildItems(CommandPaletteModel.Catalog, id => UiStrings.Get("en", id));
        var save = items.Single(i => i.Id == "save");
        Assert.Equal("Save", save.Title);
        Assert.Equal("File", save.Category);
        Assert.Equal("Save, Ctrl+S", save.AutomationName);

        var wrap = items.Single(i => i.Id == "wordWrap");
        Assert.Equal("Enable word wrap", wrap.Title);
        Assert.Equal("Enable word wrap", wrap.AutomationName);
    }
}
