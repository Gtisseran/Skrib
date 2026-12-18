using System;
using System.Collections.Generic;

namespace Skrib;

/// <summary>
/// Ordered list of tabs with one active tab: adding and closing rules, and which tab takes
/// over when the active one goes away. Deliberately free of any WinUI dependency so the
/// rules stay verifiable headlessly (same contract as RecentFilesList / ResumeSession).
/// </summary>
public sealed class TabList<T> where T : class
{
    private readonly List<T> _items = new();
    private int _activeIndex = -1;

    /// <summary>The tabs in display order.</summary>
    public IReadOnlyList<T> Items => _items;

    public int Count => _items.Count;

    /// <summary>Index of the active tab, or -1 while the list is empty.</summary>
    public int ActiveIndex => _activeIndex;

    /// <summary>The active tab, or null while the list is empty.</summary>
    public T? Active => _activeIndex >= 0 && _activeIndex < _items.Count ? _items[_activeIndex] : null;

    /// <summary>Appends a tab at the end and makes it active; returns its index.</summary>
    public int Add(T tab)
    {
        ArgumentNullException.ThrowIfNull(tab);
        _items.Add(tab);
        _activeIndex = _items.Count - 1;
        return _activeIndex;
    }

    /// <summary>
    /// Inserts a tab right after the active one (at the start when no tab is active) and
    /// makes it active; returns its index.
    /// </summary>
    public int AddAfterActive(T tab)
    {
        ArgumentNullException.ThrowIfNull(tab);
        int index = _activeIndex >= 0 ? _activeIndex + 1 : 0;
        _items.Insert(index, tab);
        _activeIndex = index;
        return index;
    }

    /// <summary>Makes the tab at <paramref name="index"/> active; false for an invalid index.</summary>
    public bool SetActive(int index)
    {
        if (index < 0 || index >= _items.Count) return false;
        _activeIndex = index;
        return true;
    }

    /// <summary>
    /// Removes the tab at <paramref name="index"/> and returns it (null for an invalid index).
    /// When the active tab goes away, the tab that takes its place (to the right, else to the
    /// left) becomes active; removing a tab before the active one keeps the same tab active.
    /// </summary>
    public T? Close(int index)
    {
        if (index < 0 || index >= _items.Count) return null;
        T removed = _items[index];
        _items.RemoveAt(index);
        if (_items.Count == 0)
        {
            _activeIndex = -1;
        }
        else if (index < _activeIndex)
        {
            _activeIndex--;
        }
        else if (index == _activeIndex)
        {
            _activeIndex = Math.Min(index, _items.Count - 1);
        }
        return removed;
    }
}

/// <summary>
/// Labels shown on the tab bar: the file name for a named document, or a numbered
/// "Untitled" when several untitled tabs share the bar, plus "*" while there are unsaved
/// changes (same mark as the title bar).
/// </summary>
public static class TabTitles
{
    /// <summary>
    /// Builds one label per tab, in order. <paramref name="fileNames"/> carries the file name
    /// of each tab (null or blank for an untitled tab), <paramref name="modified"/> the
    /// unsaved-changes mark. Untitled tabs are numbered only when more than one is open:
    /// a single untitled tab keeps the plain <paramref name="untitled"/> label.
    /// </summary>
    public static List<string> Build(
        IReadOnlyList<string?> fileNames,
        IReadOnlyList<bool> modified,
        string untitled,
        string numberedUntitledFormat)
    {
        ArgumentNullException.ThrowIfNull(fileNames);
        ArgumentNullException.ThrowIfNull(modified);
        if (fileNames.Count != modified.Count)
        {
            throw new ArgumentException("Each tab needs a name and a modified mark.", nameof(modified));
        }

        int untitledTotal = 0;
        for (int i = 0; i < fileNames.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(fileNames[i])) untitledTotal++;
        }

        var labels = new List<string>(fileNames.Count);
        int number = 0;
        for (int i = 0; i < fileNames.Count; i++)
        {
            string name;
            if (!string.IsNullOrWhiteSpace(fileNames[i]))
            {
                name = fileNames[i]!;
            }
            else
            {
                number++;
                name = untitledTotal > 1
                    ? string.Format(numberedUntitledFormat, number)
                    : untitled;
            }
            labels.Add(modified[i] ? name + "*" : name);
        }
        return labels;
    }
}
