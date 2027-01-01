using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Windows.Storage;

namespace Skrib
{
    // Tabs half of MainWindow: one window, one editor, one tab bar. Each tab keeps the state
    // of its document (file, text, save format, caret) while another tab is shown. The menu,
    // the settings page, the search bar and the single draft stay shared by all tabs.
    public sealed partial class MainWindow
    {
        private sealed class DocumentTab
        {
            public StorageFile? File;
            public string Text = string.Empty;
            public bool IsDirty;
            public string DiskText = string.Empty;
            public TextFileEncoding DiskEncoding = TextFileEncoding.Utf8NoBom;
            public LineEnding DiskLineEnding = LineEnding.CrLf;
            public TextFileEncoding Encoding = TextFileEncoding.Utf8NoBom;
            public LineEnding LineEnding = LineEnding.CrLf;
            public bool ShowMarkdownPreview;
            public int SelectionStart;
            public int SelectionLength;
            public double ScrollOffset;
            public DateTime? KnownWriteTimeUtc;
            public DateTime? ExternalDismissedAt;
            public bool ExternalDismissed;
        }

        private readonly TabList<DocumentTab> _tabs = new();
        private bool _suppressTabBar;
        private List<string>? _renderedTabLabels;
        private int _renderedActiveTabIndex = -1;
        private bool _renderedTabDark;

        // Colours of the active tab and of the hover feedback, per theme. The active tab also
        // gets a bold label and an accent underline, so state never relies on colour alone.
        private static readonly Windows.UI.Color TabActiveDarkBg = Windows.UI.Color.FromArgb(0xFF, 0x32, 0x32, 0x32);
        private static readonly Windows.UI.Color TabActiveLightBg = Windows.UI.Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
        private static readonly Windows.UI.Color TabActiveHoverDark = Windows.UI.Color.FromArgb(0xFF, 0x3D, 0x3D, 0x3D);
        private static readonly Windows.UI.Color TabActiveHoverLight = Windows.UI.Color.FromArgb(0xFF, 0xF2, 0xF2, 0xF2);
        private static readonly Windows.UI.Color TabAccentDark = Windows.UI.Color.FromArgb(0xFF, 0x60, 0xCD, 0xFF);
        private static readonly Windows.UI.Color TabAccentLight = Windows.UI.Color.FromArgb(0xFF, 0x00, 0x5F, 0xB8);
        private static readonly Windows.UI.Color TabHoverDark = Windows.UI.Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF);
        private static readonly Windows.UI.Color TabHoverLight = Windows.UI.Color.FromArgb(0x1A, 0x00, 0x00, 0x00);

        #region Tabs

        // Copies the live editor state into the active tab. The active tab is the single
        // source of truth for the UI; its snapshot is what keeps it while another tab shows.
        private void CaptureActiveTab()
        {
            if (_tabs.Active is not DocumentTab tab) return;
            tab.File = _currentFile;
            tab.Text = Editor.Text;
            tab.IsDirty = _isDirty;
            tab.DiskText = _diskText;
            tab.DiskEncoding = _diskEncoding;
            tab.DiskLineEnding = _diskLineEnding;
            tab.Encoding = _currentFileEncoding;
            tab.LineEnding = _currentFileLineEnding;
            tab.ShowMarkdownPreview = _showMarkdownPreview;
            tab.SelectionStart = Editor.SelectionStart;
            tab.SelectionLength = Editor.SelectionLength;
            tab.ScrollOffset = _editorScrollViewer?.VerticalOffset ?? 0;
            tab.KnownWriteTimeUtc = _knownWriteTimeUtc;
            tab.ExternalDismissedAt = _externalChangeDismissedAt;
            tab.ExternalDismissed = _externalChangeDismissed;
        }

        // Loads the active tab's snapshot into the shared editor, preview and status bar.
        // UpdateTitle refreshes the window title and the tab bar too.
        private void ApplyActiveTabToUi()
        {
            if (_tabs.Active is not DocumentTab tab) return;

            _currentFile = tab.File;
            _currentFileEncoding = tab.Encoding;
            _currentFileLineEnding = tab.LineEnding;
            _diskText = tab.DiskText;
            _diskEncoding = tab.DiskEncoding;
            _diskLineEnding = tab.DiskLineEnding;

            _suppressDirty = true;
            try
            {
                Editor.Text = tab.Text;
            }
            finally
            {
                _loadedText = Editor.Text;
                _suppressDirty = false;
            }
            _isDirty = tab.IsDirty;

            _lineStartsValid = false;
            _cachedMatches = null;
            _searchMatchIndex = 0;

            SetMarkdownPreview(tab.ShowMarkdownPreview && IsMarkdownFile());
            UpdateFormatText();
            UpdateTitle();
            UpdateCaretInfo();

            int start = Math.Clamp(tab.SelectionStart, 0, Editor.Text.Length);
            int length = Math.Clamp(tab.SelectionLength, 0, Editor.Text.Length - start);
            Editor.Select(start, length);

            _pendingScrollOffset = tab.ScrollOffset;
            _ = DispatcherQueue.TryEnqueue(ApplyPendingScroll);

            ExternalChangeBar.Visibility = Visibility.Collapsed;
            _knownWriteTimeUtc = tab.KnownWriteTimeUtc;
            _externalChangeDismissedAt = tab.ExternalDismissedAt;
            _externalChangeDismissed = tab.ExternalDismissed;
            _externalChangeDecision = ExternalChange.Decision.Ignore;

            if (SearchBar.Visibility == Visibility.Visible)
            {
                UpdateSearchCount();
            }
            RefreshSyntaxHighlighting();
        }

        // Shows the tab at <paramref name="index"/> without asking anything: unsaved work
        // stays in its own tab with its modified mark.
        private void SwitchToTab(int index)
        {
            if (index < 0 || index >= _tabs.Count || index == _tabs.ActiveIndex) return;
            SaveDraft();
            CaptureActiveTab();
            _tabs.SetActive(index);
            ApplyActiveTabToUi();
            SaveDraft();
        }

        // Moves to the next (+1) or previous (-1) tab, wrapping around the ends.
        private void SwitchRelativeTab(int step)
        {
            if (_tabs.Count <= 1) return;
            int next = (_tabs.ActiveIndex + step + _tabs.Count) % _tabs.Count;
            SwitchToTab(next);
        }

        private void NextTab_Click(object sender, RoutedEventArgs e)
        {
            SwitchRelativeTab(1);
        }

        private void PreviousTab_Click(object sender, RoutedEventArgs e)
        {
            SwitchRelativeTab(-1);
        }

        // Brings the tab that already holds <paramref name="path"/> forward; false when no
        // tab has that file.
        private bool ActivateTabForPath(string? path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            for (int i = 0; i < _tabs.Count; i++)
            {
                StorageFile? file = i == _tabs.ActiveIndex ? _currentFile : _tabs.Items[i].File;
                if (!string.IsNullOrEmpty(file?.Path)
                    && string.Equals(file!.Path, path, StringComparison.OrdinalIgnoreCase))
                {
                    SwitchToTab(i);
                    return true;
                }
            }
            return false;
        }

        // True for an untitled tab that was never edited: it can receive the next opened file.
        private bool IsActiveTabPristine()
        {
            return _currentFile == null && !_isDirty && Editor.Text.Length == 0;
        }

        private void NewTab()
        {
            // An untouched untitled tab already is the empty tab a new one would give.
            if (IsActiveTabPristine())
            {
                Editor.Focus(FocusState.Programmatic);
                return;
            }
            SaveDraft();
            CaptureActiveTab();
            _tabs.AddAfterActive(new DocumentTab());
            ApplyActiveTabToUi();
            Editor.Focus(FocusState.Programmatic);
        }

        private void NewTab_Click(object sender, RoutedEventArgs e)
        {
            NewTab();
        }

        private void CloseTab_Click(object sender, RoutedEventArgs e)
        {
            _ = CloseTabAsync(_tabs.ActiveIndex);
        }

        private async void TabCloseButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is Button { Tag: int index })
                {
                    await CloseTabAsync(index);
                }
            }
            catch (Exception ex)
            {
                Debug.Write($"Error closing the tab: {ex.Message}");
            }
        }

        private async Task CloseTabAsync(int index)
        {
            if (index < 0 || index >= _tabs.Count) return;
            SwitchToTab(index);
            if (!await AskSaveIfNeededAsync()) return;

            ClearDraftIfOwned();
            _tabs.Close(_tabs.ActiveIndex);
            // The window stays open with a fresh untitled tab when the last tab is closed.
            if (_tabs.Count == 0)
            {
                _tabs.Add(new DocumentTab());
            }
            ApplyActiveTabToUi();
            SaveDraft();
            Editor.Focus(FocusState.Programmatic);
        }

        private bool AnyTabDirty()
        {
            foreach (var tab in _tabs.Items)
            {
                if (tab.IsDirty) return true;
            }
            return false;
        }

        // Runs the save prompt for every modified tab before the window closes. The tab the
        // user started on is shown again when every prompt passes.
        private async Task<bool> ConfirmCloseAllTabsAsync()
        {
            int original = _tabs.ActiveIndex;
            CaptureActiveTab();
            for (int i = 0; i < _tabs.Count; i++)
            {
                if (!_tabs.Items[i].IsDirty) continue;
                if (i != _tabs.ActiveIndex)
                {
                    _tabs.SetActive(i);
                    ApplyActiveTabToUi();
                }
                bool proceed;
                try
                {
                    proceed = await AskSaveIfNeededAsync();
                }
                catch (Exception ex)
                {
                    // A failed save must never close the window with changes lost.
                    Debug.Write($"Error saving on window close: {ex.Message}");
                    proceed = false;
                }
                CaptureActiveTab();
                if (!proceed)
                {
                    if (_tabs.ActiveIndex != original)
                    {
                        _tabs.SetActive(original);
                        ApplyActiveTabToUi();
                    }
                    return false;
                }
            }
            if (_tabs.ActiveIndex != original)
            {
                _tabs.SetActive(original);
                ApplyActiveTabToUi();
            }
            return true;
        }

        private void TabBarList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressTabBar || !_isInitialized) return;
            int index = TabBarList.SelectedIndex;
            if (index >= 0 && index != _tabs.ActiveIndex)
            {
                SwitchToTab(index);
            }
        }

        // Keeps the tab strip within the row and the new-tab button right after the last
        // visible tab: the list is capped so the button never leaves the window.
        private void TabBarHost_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (TabBarList is null) return;
            // 12 px right padding + 40 px button + 6 px gap.
            double available = Math.Max(0, e.NewSize.Width - 58);
            if (Math.Abs(TabBarList.MaxWidth - available) < 1) return;
            TabBarList.MaxWidth = available;
            BringActiveTabIntoView();
        }

        // Rebuilds the tab bar only when a label changed; a plain selection move restyles
        // the existing items, so they are not recreated under the click that selected them.
        private void UpdateTabBar()
        {
            if (TabBarList is null) return;
            if (MenuNextTab != null && MenuPrevTab != null)
            {
                bool many = _tabs.Count > 1;
                MenuNextTab.IsEnabled = many;
                MenuPrevTab.IsEnabled = many;
            }

            var names = new List<string?>(_tabs.Count);
            var paths = new List<string?>(_tabs.Count);
            var modified = new List<bool>(_tabs.Count);
            for (int i = 0; i < _tabs.Count; i++)
            {
                bool active = i == _tabs.ActiveIndex;
                var tab = _tabs.Items[i];
                StorageFile? file = active ? _currentFile : tab.File;
                names.Add(file?.Name);
                paths.Add(file?.Path);
                modified.Add(active ? _isDirty : tab.IsDirty);
            }
            var labels = TabTitles.Build(names, modified, S("doc.untitled"), S("tab.untitledNumbered"));
            bool dark = (this.Content as FrameworkElement)?.ActualTheme == ElementTheme.Dark;

            if (_renderedTabLabels != null && _renderedTabLabels.SequenceEqual(labels))
            {
                // A theme switch keeps the labels and the active tab, but the colours below
                // depend on the theme: restyle so they follow Light, Dark and System.
                if (_renderedActiveTabIndex != _tabs.ActiveIndex || _renderedTabDark != dark)
                {
                    _renderedActiveTabIndex = _tabs.ActiveIndex;
                    _renderedTabDark = dark;
                    _suppressTabBar = true;
                    try
                    {
                        TabBarList.SelectedIndex = _tabs.ActiveIndex;
                    }
                    finally
                    {
                        _suppressTabBar = false;
                    }
                    RestyleTabItems(dark);
                    BringActiveTabIntoView();
                }
                return;
            }

            _suppressTabBar = true;
            try
            {
                TabBarList.Items.Clear();
                for (int i = 0; i < labels.Count; i++)
                {
                    TabBarList.Items.Add(CreateTabItem(i, labels[i], paths[i], i == _tabs.ActiveIndex, dark));
                }
                TabBarList.SelectedIndex = _tabs.ActiveIndex;
            }
            finally
            {
                _suppressTabBar = false;
            }
            _renderedTabLabels = labels;
            _renderedActiveTabIndex = _tabs.ActiveIndex;
            _renderedTabDark = dark;
            BringActiveTabIntoView();
        }

        private void RestyleTabItems(bool dark)
        {
            for (int i = 0; i < TabBarList.Items.Count; i++)
            {
                if (TabBarList.Items[i] is ListViewItem item)
                {
                    StyleTabItem(item, i == _tabs.ActiveIndex, dark);
                }
            }
        }

        private void BringActiveTabIntoView()
        {
            try
            {
                if (_tabs.ActiveIndex >= 0 && _tabs.ActiveIndex < TabBarList.Items.Count)
                {
                    TabBarList.ScrollIntoView(TabBarList.Items[_tabs.ActiveIndex]);
                }
            }
            catch (Exception ex)
            {
                Debug.Write($"Error scrolling the tab bar: {ex.Message}");
            }
        }

        private ListViewItem CreateTabItem(int index, string label, string? path, bool active, bool dark)
        {
            var title = new TextBlock
            {
                Text = label,
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 200,
            };
            if (!string.IsNullOrEmpty(path))
            {
                ToolTipService.SetToolTip(title, path);
            }

            var close = new Button
            {
                Content = new FontIcon { Glyph = "\uE711", FontSize = 10 },
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                Margin = new Thickness(0),
                Width = 28,
                Height = 28,
                MinWidth = 0,
                CornerRadius = new CornerRadius(6),
                VerticalAlignment = VerticalAlignment.Center,
                Tag = index,
            };
            string closeLabel = string.Format(S("tab.closeNamed"), label);
            ToolTipService.SetToolTip(close, closeLabel);
            AutomationProperties.SetName(close, closeLabel);
            close.Click += TabCloseButton_Click;

            var stack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
            };
            stack.Children.Add(title);
            stack.Children.Add(close);

            var content = new Border
            {
                CornerRadius = new CornerRadius(8, 8, 0, 0),
                Padding = new Thickness(14, 0, 6, 0),
                Height = 40,
                VerticalAlignment = VerticalAlignment.Center,
                Child = stack,
            };

            var item = new ListViewItem
            {
                Content = content,
                MinHeight = 40,
                MinWidth = 0,
                Padding = new Thickness(0),
                Margin = new Thickness(6, 0, 0, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            };
            // The content Border draws every state (rest, hover, active) with the same
            // rounded shape; the list item only keeps the keyboard focus rectangle. Its own
            // state backgrounds stay transparent so hover does not draw a square behind the
            // rounded tab.
            var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            item.Resources["ListViewItemBackgroundPointerOver"] = transparent;
            item.Resources["ListViewItemBackgroundPressed"] = transparent;
            item.Resources["ListViewItemBackgroundSelected"] = transparent;
            item.Resources["ListViewItemBackgroundSelectedPointerOver"] = transparent;
            item.Resources["ListViewItemBackgroundSelectedPressed"] = transparent;
            item.PointerEntered += (_, _) => SetTabHover(item, true);
            item.PointerExited += (_, _) => SetTabHover(item, false);
            StyleTabItem(item, active, dark);
            return item;
        }

        // Hover feedback lives on the tab's own Border (see StyleTabItem). The flag is kept
        // in Tag so a selection change or a theme switch can restyle an item without
        // losing whether the pointer is still over it.
        private void SetTabHover(ListViewItem item, bool hovered)
        {
            if ((item.Tag is true) == hovered) return;
            item.Tag = hovered;
            bool dark = (this.Content as FrameworkElement)?.ActualTheme == ElementTheme.Dark;
            StyleTabItem(item, item.IsSelected, dark);
        }

        private static void StyleTabItem(ListViewItem item, bool active, bool dark)
        {
            if (item.Content is not Border border) return;
            bool hovered = item.Tag is true;
            var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            border.Background = active
                ? new SolidColorBrush(dark
                    ? (hovered ? TabActiveHoverDark : TabActiveDarkBg)
                    : (hovered ? TabActiveHoverLight : TabActiveLightBg))
                : (hovered ? new SolidColorBrush(dark ? TabHoverDark : TabHoverLight) : transparent);
            border.BorderBrush = active
                ? new SolidColorBrush(dark ? TabAccentDark : TabAccentLight)
                : transparent;
            border.BorderThickness = new Thickness(0, 0, 0, active ? 3 : 0);
            if (border.Child is StackPanel stack)
            {
                if (stack.Children.Count > 0 && stack.Children[0] is TextBlock title)
                {
                    title.FontWeight = active
                        ? Microsoft.UI.Text.FontWeights.SemiBold
                        : Microsoft.UI.Text.FontWeights.Normal;
                    // Inactive text stays above 4.5:1 on the light and dark backdrops;
                    // hover lifts it without reaching the active weight.
                    title.Opacity = active ? 1.0 : (hovered ? 0.85 : 0.68);
                }
                if (stack.Children.Count > 1 && stack.Children[1] is Button close)
                {
                    close.Opacity = active ? 0.9 : (hovered ? 0.85 : 0.65);
                }
            }
        }

        #endregion
    }
}
