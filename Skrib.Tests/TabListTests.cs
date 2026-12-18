using Skrib;

namespace Skrib.Tests;

/// <summary>
/// Tabs share one editor: these tests pin which tab becomes active after adding or closing
/// a tab, and how untitled tabs and the modified mark show on the tab bar.
/// </summary>
public class TabListTests
{
    private sealed class Tab
    {
        public string Name { get; }
        public Tab(string name) => Name = name;
    }

    [Fact]
    public void Add_AppendsAndActivates()
    {
        var tabs = new TabList<Tab>();
        var a = new Tab("a");
        var b = new Tab("b");

        Assert.Equal(0, tabs.Add(a));
        Assert.Equal(1, tabs.Add(b));
        Assert.Equal(1, tabs.ActiveIndex);
        Assert.Same(b, tabs.Active);
        Assert.Equal(new[] { a, b }, tabs.Items);
    }

    [Fact]
    public void AddAfterActive_InsertsNextToTheActiveTabAndActivatesIt()
    {
        var tabs = new TabList<Tab>();
        var a = new Tab("a");
        var b = new Tab("b");
        var c = new Tab("c");
        tabs.Add(a);
        tabs.Add(c);
        tabs.SetActive(0);

        int index = tabs.AddAfterActive(b);

        Assert.Equal(1, index);
        Assert.Equal(new[] { a, b, c }, tabs.Items);
        Assert.Same(b, tabs.Active);
    }

    [Fact]
    public void SetActive_RejectsAnIndexOutsideTheList()
    {
        var tabs = new TabList<Tab>();
        tabs.Add(new Tab("a"));

        Assert.False(tabs.SetActive(-1));
        Assert.False(tabs.SetActive(1));
        Assert.Equal(0, tabs.ActiveIndex);
        Assert.True(tabs.SetActive(0));
    }

    [Fact]
    public void Close_ActiveTab_SelectsTheNextTabToTheRight()
    {
        var tabs = new TabList<Tab>();
        var a = new Tab("a");
        var b = new Tab("b");
        var c = new Tab("c");
        tabs.Add(a);
        tabs.Add(b);
        tabs.Add(c);
        tabs.SetActive(1);

        var removed = tabs.Close(1);

        Assert.Same(b, removed);
        Assert.Equal(new[] { a, c }, tabs.Items);
        Assert.Same(c, tabs.Active);
    }

    [Fact]
    public void Close_LastActiveTab_SelectsTheTabToTheLeft()
    {
        var tabs = new TabList<Tab>();
        var a = new Tab("a");
        var b = new Tab("b");
        tabs.Add(a);
        tabs.Add(b);

        tabs.Close(1);

        Assert.Same(a, tabs.Active);
        Assert.Equal(0, tabs.ActiveIndex);
    }

    [Fact]
    public void Close_TabBeforeTheActiveOne_KeepsTheSameTabActive()
    {
        var tabs = new TabList<Tab>();
        var a = new Tab("a");
        var b = new Tab("b");
        var c = new Tab("c");
        tabs.Add(a);
        tabs.Add(b);
        tabs.Add(c);
        tabs.SetActive(2);

        tabs.Close(0);

        Assert.Same(c, tabs.Active);
        Assert.Equal(1, tabs.ActiveIndex);
    }

    [Fact]
    public void Close_LastRemainingTab_LeavesTheListEmpty()
    {
        var tabs = new TabList<Tab>();
        tabs.Add(new Tab("a"));

        Assert.NotNull(tabs.Close(0));
        Assert.Equal(0, tabs.Count);
        Assert.Equal(-1, tabs.ActiveIndex);
        Assert.Null(tabs.Active);
        Assert.Null(tabs.Close(0));
    }

    [Fact]
    public void TabTitles_OneUntitledTabHasNoNumber()
    {
        var labels = TabTitles.Build(
            new string?[] { null, "notes.md" },
            new[] { false, false },
            "Untitled", "Untitled {0}");

        Assert.Equal(new[] { "Untitled", "notes.md" }, labels);
    }

    [Fact]
    public void TabTitles_SeveralUntitledTabsAreNumberedInOrder()
    {
        var labels = TabTitles.Build(
            new string?[] { null, "notes.md", null },
            new[] { false, false, false },
            "Untitled", "Untitled {0}");

        Assert.Equal(new[] { "Untitled 1", "notes.md", "Untitled 2" }, labels);
    }

    [Fact]
    public void TabTitles_ModifiedTabsCarryTheStar()
    {
        var labels = TabTitles.Build(
            new string?[] { "notes.md", null },
            new[] { true, true },
            "Sans titre", "Sans titre {0}");

        Assert.Equal(new[] { "notes.md*", "Sans titre*" }, labels);
    }

    [Fact]
    public void TabTitles_RejectsMismatchedLists()
    {
        Assert.Throws<ArgumentException>(() => TabTitles.Build(
            new string?[] { "a" },
            new[] { true, false },
            "Untitled", "Untitled {0}"));
    }
}
