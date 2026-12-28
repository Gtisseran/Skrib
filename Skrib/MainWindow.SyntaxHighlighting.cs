using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Windows.Foundation;
using Windows.Storage;
using Windows.UI;

namespace Skrib
{
    // Syntax highlighting half of MainWindow. The TextBox stays the only editor: while
    // highlighting is on, its own glyphs are transparent and a RichTextBlock behind it
    // shows the same text with colors. The caret is drawn by the system with pixel
    // inversion, so it stays visible, and the selection highlight of the TextBox still
    // covers the colored layer. The document text is never modified.
    public sealed partial class MainWindow
    {
        /// <summary>
        /// Above this length the document stays plain: rebuilding thousands of colored runs on
        /// every keystroke would make typing lag on very large files.
        /// </summary>
        private const int MaxSyntaxLength = 150_000;

        private const int SyntaxTabWidth = 8;

        private bool _syntaxReady;
        private bool _syntaxEnabled = SettingsDefaults.SyntaxHighlighting;
        private bool _syntaxAutoDetect = true;
        private string _syntaxThemeKey = SyntaxThemes.DefaultKey;
        private string _syntaxManualKey = SyntaxLanguages.NoneKey;
        private string _syntaxIgnored = string.Empty;

        private bool _syntaxLayerActive;
        private SyntaxLanguage _syntaxLanguage = SyntaxLanguage.None;
        private bool _syntaxForegroundHidden;
        private readonly Dictionary<SyntaxKind, SolidColorBrush> _syntaxBrushes = new();
        private string _syntaxBrushKey = string.Empty;
        private SyntaxPalette? _syntaxPalette;
        private string _syntaxBackdropKey = string.Empty;
        private TranslateTransform? _syntaxTranslate;
        private double _syntaxLineHeight;
        private bool _syncingSyntax;
        // Selection highlight drawn by the colored layer itself, behind its glyphs: the
        // TextBox one is hidden while the layer is active because it would paint over them.
        private readonly List<int> _syntaxSourceLineStarts = new();
        private readonly List<int> _syntaxSourceLineEnds = new();
        private readonly List<int> _syntaxLayerLineStarts = new();
        private int _syntaxLayerTextLength;

        private static readonly string[] SyntaxForegroundKeys =
        {
            "TextControlForeground",
            "TextControlForegroundPointerOver",
            "TextControlForegroundFocused",
            "TextControlForegroundDisabled",
        };

        #region Settings

        private void ApplySavedSyntaxSettings()
        {
            try
            {
                var settings = ApplicationData.Current.LocalSettings.Values;
                if (settings["SyntaxHighlighting"] is bool enabled) _syntaxEnabled = enabled;
                if (settings["SyntaxAutoDetect"] is bool auto) _syntaxAutoDetect = auto;
                if (settings["SyntaxTheme"] is string theme) _syntaxThemeKey = SyntaxThemes.NormalizeKey(theme);
                if (settings["SyntaxLanguage"] is string language) _syntaxManualKey = SyntaxLanguages.Key(SyntaxLanguages.FromKey(language));
                if (settings["SyntaxIgnoredExtensions"] is string ignored) _syntaxIgnored = ignored;
            }
            catch (Exception ex)
            {
                Debug.Write($"Error loading syntax settings: {ex.Message}");
            }

            _syncingSyntax = true;
            try
            {
                SyntaxToggle.IsOn = _syntaxEnabled;
                SyntaxAutoDetectToggle.IsOn = _syntaxAutoDetect;
                SyntaxIgnoredBox.Text = _syntaxIgnored;
                SelectSyntaxThemeItem();
                UpdateSyntaxLanguageItems();
            }
            finally
            {
                _syncingSyntax = false;
            }
            UpdateSyntaxStateTexts();
            _syntaxReady = true;
            RefreshSyntaxHighlighting();
        }

        private static void SaveSyntaxSetting(string key, object value)
        {
            try { ApplicationData.Current.LocalSettings.Values[key] = value; }
            catch (Exception ex) { Debug.Write($"Error saving {key}: {ex.Message}"); }
        }

        private void SyntaxToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized || _syncingSyntax) return;
            _syntaxEnabled = SyntaxToggle.IsOn;
            SaveSyntaxSetting("SyntaxHighlighting", _syntaxEnabled);
            UpdateSyntaxStateTexts();
            RefreshSyntaxHighlighting();
        }

        private void SyntaxThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized || _syncingSyntax) return;
            if (SyntaxThemeComboBox.SelectedItem is not ComboBoxItem item || item.Tag is not string tag) return;
            _syntaxThemeKey = SyntaxThemes.NormalizeKey(tag);
            SaveSyntaxSetting("SyntaxTheme", _syntaxThemeKey);
            RefreshSyntaxHighlighting();
        }

        private void SyntaxAutoDetectToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized || _syncingSyntax) return;
            _syntaxAutoDetect = SyntaxAutoDetectToggle.IsOn;
            SaveSyntaxSetting("SyntaxAutoDetect", _syntaxAutoDetect);
            UpdateSyntaxStateTexts();
            RefreshSyntaxHighlighting();
        }

        private void SyntaxLanguageComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized || _syncingSyntax) return;
            if (SyntaxLanguageComboBox.SelectedItem is not ComboBoxItem item || item.Tag is not string tag) return;
            _syntaxManualKey = SyntaxLanguages.Key(SyntaxLanguages.FromKey(tag));
            SaveSyntaxSetting("SyntaxLanguage", _syntaxManualKey);
            RefreshSyntaxHighlighting();
        }

        private void SyntaxIgnoredBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!_isInitialized || _syncingSyntax) return;
            _syntaxIgnored = SyntaxIgnoredBox.Text ?? string.Empty;
            SaveSyntaxSetting("SyntaxIgnoredExtensions", _syntaxIgnored);
            RefreshSyntaxHighlighting();
        }

        private void SelectSyntaxThemeItem()
        {
            string wanted = SyntaxThemes.NormalizeKey(_syntaxThemeKey);
            for (int i = 0; i < SyntaxThemeComboBox.Items.Count; i++)
            {
                if (SyntaxThemeComboBox.Items[i] is ComboBoxItem item && item.Tag is string tag && tag == wanted)
                {
                    SyntaxThemeComboBox.SelectedIndex = i;
                    return;
                }
            }
        }

        // Rebuilds the language list in the active language and keeps the manual choice.
        private void UpdateSyntaxLanguageItems()
        {
            if (SyntaxLanguageComboBox is null) return;
            bool previous = _syncingSyntax;
            _syncingSyntax = true;
            try
            {
                SyntaxLanguageComboBox.Items.Clear();
                foreach (var language in SyntaxLanguages.All)
                {
                    SyntaxLanguageComboBox.Items.Add(MakeSyntaxLanguageItem(
                        SyntaxLanguages.Key(language), S(SyntaxLanguages.NameId(language))));
                }
                SyntaxLanguageComboBox.Items.Insert(0, MakeSyntaxLanguageItem(
                    SyntaxLanguages.NoneKey, S(SyntaxLanguages.NameId(SyntaxLanguage.None))));
                string wanted = SyntaxLanguages.Key(SyntaxLanguages.FromKey(_syntaxManualKey));
                for (int i = 0; i < SyntaxLanguageComboBox.Items.Count; i++)
                {
                    if (SyntaxLanguageComboBox.Items[i] is ComboBoxItem item && item.Tag is string tag && tag == wanted)
                    {
                        SyntaxLanguageComboBox.SelectedIndex = i;
                        break;
                    }
                }
            }
            finally
            {
                _syncingSyntax = previous;
            }
        }

        private static ComboBoxItem MakeSyntaxLanguageItem(string key, string name)
        {
            return new ComboBoxItem { Content = name, Tag = key };
        }

        // Sub-options are hidden while the master switch is off.
        private void UpdateSyntaxStateTexts()
        {
            SyntaxDetailsCard.Visibility = SyntaxToggle.IsOn ? Visibility.Visible : Visibility.Collapsed;
        }

        #endregion

        #region Activation and rendering

        // The language that applies to the open document: the excluded extensions win, then
        // the automatic detection, then the manual choice (which also covers untitled files
        // and extensions the detector does not know).
        private SyntaxLanguage ResolveSyntaxLanguage()
        {
            if (!_syntaxEnabled) return SyntaxLanguage.None;
            string? path = _currentFile?.Path;
            if (SyntaxLanguages.IsIgnored(path, _syntaxIgnored)) return SyntaxLanguage.None;
            if (_syntaxAutoDetect)
            {
                var detected = SyntaxLanguages.Detect(path);
                if (detected != SyntaxLanguage.None) return detected;
            }
            return SyntaxLanguages.FromKey(_syntaxManualKey);
        }

        // Recomputes whether the layer shows and, when it does, recolors the whole text.
        // Called on text edits, file switches, settings changes and theme changes.
        private void RefreshSyntaxHighlighting()
        {
            if (!_syntaxReady) return;
            try
            {
                var language = ResolveSyntaxLanguage();
                string text = Editor.Text ?? string.Empty;
                bool active = language != SyntaxLanguage.None && !_showMarkdownPreview && text.Length <= MaxSyntaxLength;
                _syntaxLanguage = active ? language : SyntaxLanguage.None;
                if (active != _syntaxLayerActive)
                {
                    _syntaxLayerActive = active;
                    ApplySyntaxForegroundHidden(active);
                    try { ApplyEditorBg(EditorBgToggle != null && EditorBgToggle.IsOn, save: false); }
                    catch (Exception ex) { Debug.Write($"Error applying editor background for highlighting: {ex.Message}"); }
                    SyntaxLayerHost.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                }
                if (!active) return;
                UpdateSyntaxBackdrop();
                RenderSyntaxText(text, _syntaxLanguage);
                UpdateSyntaxSelectionHighlight();
                SyncSyntaxLayerLayout();
            }
            catch (Exception ex)
            {
                Debug.Write($"Error refreshing syntax highlighting: {ex.Message}");
            }
        }

        // Hides the TextBox glyphs while the colored layer is behind it. The resources cover
        // the hover and focus visual states; the caret does not use the foreground and stays
        // visible.
        private void ApplySyntaxForegroundHidden(bool hidden)
        {
            if (_syntaxForegroundHidden == hidden) return;
            _syntaxForegroundHidden = hidden;
            try
            {
                if (hidden)
                {
                    var clear = new SolidColorBrush(Colors.Transparent);
                    Editor.Foreground = clear;
                    foreach (string key in SyntaxForegroundKeys) Editor.Resources[key] = clear;
                    // The colored layer draws the selection highlight itself (behind its
                    // glyphs); the TextBox highlight would paint an opaque rectangle over it.
                    var clearSelection = new SolidColorBrush(Colors.Transparent);
                    Editor.SelectionHighlightColor = clearSelection;
                    Editor.Resources["TextControlSelectionHighlightColor"] = clearSelection;
                }
                else
                {
                    // An explicit foreground is restored: clearing the local value left the
                    // TextBox transparent after the layer had hidden it (the text vanished
                    // when highlighting was switched off).
                    Editor.Foreground = GetEditorTextBrush();
                    // Restore a visible native selection highlight explicitly: clearing the
                    // local value after the transparent override left the selection invisible.
                    Editor.SelectionHighlightColor = new SolidColorBrush(GetAccentColor());
                    Editor.Resources.Remove("TextControlSelectionHighlightColor");
                    foreach (string key in SyntaxForegroundKeys) Editor.Resources.Remove(key);
                }
            }
            catch (Exception ex)
            {
                Debug.Write($"Error hiding editor glyphs: {ex.Message}");
            }
        }

        private static Color GetAccentColor()
        {
            Color accent = Color.FromArgb(255, 0, 120, 215);
            try
            {
                if (Application.Current.Resources.TryGetValue("SystemAccentColor", out object? value) && value is Color color)
                    accent = color;
            }
            catch { }
            return accent;
        }

        private SolidColorBrush CreateSyntaxSelectionBrush()
        {
            Color accent = GetAccentColor();
            byte alpha = IsEditorDark() ? (byte)95 : (byte)80;
            return new SolidColorBrush(Color.FromArgb(alpha, accent.R, accent.G, accent.B));
        }

        private void UpdateSyntaxSelectionHighlight()
        {
            if (!_syntaxLayerActive) return;
            try
            {
                SyntaxLayerText.TextHighlighters.Clear();
                int length = Editor.SelectionLength;
                if (length <= 0 || _syntaxSourceLineStarts.Count == 0) return;
                string text = Editor.Text ?? string.Empty;
                int start = Math.Max(0, Math.Min(Editor.SelectionStart, text.Length));
                int end = Math.Max(start, Math.Min(start + length, text.Length));
                int layerStart = MapSourceToLayerOffset(text, start);
                int layerEnd = MapSourceToLayerOffset(text, end);
                if (layerEnd > layerStart)
                {
                    var highlighter = new TextHighlighter { Background = CreateSyntaxSelectionBrush() };
                    highlighter.Ranges.Add(new TextRange { StartIndex = layerStart, Length = layerEnd - layerStart });
                    SyntaxLayerText.TextHighlighters.Add(highlighter);
                }
            }
            catch (Exception ex)
            {
                Debug.Write($"Error updating syntax selection: {ex.Message}");
            }
        }

        private int MapSourceToLayerOffset(string text, int offset)
        {
            int count = _syntaxSourceLineStarts.Count;
            if (count == 0) return 0;
            int lo = 0, hi = count - 1, line = 0;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (_syntaxSourceLineStarts[mid] <= offset) { line = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            int start = _syntaxSourceLineStarts[line];
            int end = Math.Min(_syntaxSourceLineEnds[line], text.Length);
            int limit = Math.Min(offset, end);
            int column = 0;
            for (int i = start; i < limit; i++)
            {
                if (text[i] == '\t') column += SyntaxTabWidth - (column % SyntaxTabWidth);
                else column++;
            }
            return _syntaxLayerLineStarts[line] + column;
        }

        // The layer paints the editor background itself while it is active, because the
        // TextBox background is transparent then (so the layer shows through).
        private void UpdateSyntaxBackdrop()
        {
            try
            {
                bool transparent = EditorBgToggle != null && EditorBgToggle.IsOn;
                bool dark = IsEditorDark();
                string key = transparent ? "T" : dark ? "D" : "L";
                if (key == _syntaxBackdropKey) return;
                _syntaxBackdropKey = key;
                SyntaxLayerHost.Background = transparent
                    ? new SolidColorBrush(Colors.Transparent)
                    : new SolidColorBrush(dark ? OpaqueDarkColor : OpaqueLightColor);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error setting syntax layer background: {ex.Message}");
            }
        }

        private bool IsEditorDark()
        {
            return GetOpaqueEditorColor() == OpaqueDarkColor;
        }

        private SyntaxPalette EnsureSyntaxBrushes(bool dark)
        {
            var palette = SyntaxThemes.Get(_syntaxThemeKey, dark);
            string key = _syntaxThemeKey + (dark ? "|d" : "|l");
            if (key != _syntaxBrushKey)
            {
                _syntaxBrushKey = key;
                _syntaxBrushes.Clear();
                foreach (SyntaxKind kind in Enum.GetValues<SyntaxKind>())
                {
                    var rgb = palette.For(kind);
                    _syntaxBrushes[kind] = new SolidColorBrush(Color.FromArgb(255, rgb.R, rgb.G, rgb.B));
                }
                var text = palette.Text;
                SyntaxLayerText.Foreground = new SolidColorBrush(Color.FromArgb(255, text.R, text.G, text.B));
            }
            _syntaxPalette = palette;
            return palette;
        }

        private void RenderSyntaxText(string text, SyntaxLanguage language)
        {
            EnsureSyntaxBrushes(IsEditorDark());
            SyntaxLayerText.Blocks.Clear();
            SyntaxLayerText.TextHighlighters.Clear();
            _syntaxSourceLineStarts.Clear();
            _syntaxSourceLineEnds.Clear();
            _syntaxLayerLineStarts.Clear();
            _syntaxLayerTextLength = 0;
            if (text.Length == 0) return;

            var tokens = SyntaxTokenizer.Tokenize(text, language);
            int tokenIndex = 0;
            int n = text.Length;
            int lineStart = 0;
            while (lineStart <= n)
            {
                int lineEnd = lineStart;
                while (lineEnd < n && text[lineEnd] != '\r' && text[lineEnd] != '\n') lineEnd++;
                AddSyntaxLine(text, lineStart, lineEnd, tokens, ref tokenIndex);
                if (lineEnd >= n) break;
                lineStart = text[lineEnd] == '\r' && lineEnd + 1 < n && text[lineEnd + 1] == '\n'
                    ? lineEnd + 2
                    : lineEnd + 1;
            }
        }

        private double GetSyntaxLineHeight()
        {
            if (_syntaxLineHeight > 0) return _syntaxLineHeight;
            try
            {
                var probe = new TextBlock
                {
                    FontFamily = Editor.FontFamily,
                    FontSize = Editor.FontSize,
                    Text = string.Join('\n', System.Linq.Enumerable.Repeat("X", 1000)),
                };
                probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                _syntaxLineHeight = probe.DesiredSize.Height / 1000.0;
            }
            catch { _syntaxLineHeight = 0; }
            return _syntaxLineHeight;
        }

        private void AddSyntaxLine(string text, int lineStart, int lineEnd, List<SyntaxToken> tokens, ref int tokenIndex)
        {
            var paragraph = new Paragraph();
            // Fixed line height: bold keywords and italic comments would otherwise give their
            // paragraph a slightly taller line box than the plain TextBox line.
            double lineHeight = GetSyntaxLineHeight();
            if (lineHeight > 0)
            {
                paragraph.LineHeight = lineHeight;
                paragraph.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            }
            int layerStart = _syntaxLayerTextLength;
            int layerLength;
            if (lineStart == lineEnd)
            {
                // A non-breaking space keeps the height of an empty line.
                paragraph.Inlines.Add(new Run { Text = "\u00A0" });
                layerLength = 1;
            }
            else
            {
                int pos = lineStart;
                int column = 0;
                while (pos < lineEnd)
                {
                    while (tokenIndex < tokens.Count && tokens[tokenIndex].Start + tokens[tokenIndex].Length <= pos) tokenIndex++;
                    SyntaxKind? kind = null;
                    int segmentEnd;
                    if (tokenIndex < tokens.Count && tokens[tokenIndex].Start <= pos)
                    {
                        var token = tokens[tokenIndex];
                        kind = token.Kind;
                        segmentEnd = Math.Min(lineEnd, token.Start + token.Length);
                    }
                    else
                    {
                        segmentEnd = tokenIndex < tokens.Count ? Math.Min(lineEnd, tokens[tokenIndex].Start) : lineEnd;
                    }
                    if (segmentEnd <= pos)
                    {
                        // Defensive: never stall on an unexpected token boundary.
                        pos++;
                        continue;
                    }
                    paragraph.Inlines.Add(BuildSyntaxRun(text, pos, segmentEnd, kind, ref column));
                    pos = segmentEnd;
                }
                layerLength = column;
            }
            SyntaxLayerText.Blocks.Add(paragraph);
            _syntaxSourceLineStarts.Add(lineStart);
            _syntaxSourceLineEnds.Add(lineEnd);
            _syntaxLayerLineStarts.Add(layerStart);
            // TextHighlighter ranges ignore the paragraph breaks between blocks.
            _syntaxLayerTextLength = layerStart + layerLength;
        }

        private Run BuildSyntaxRun(string text, int start, int end, SyntaxKind? kind, ref int column)
        {
            int length = end - start;
            string slice;
            if (text.IndexOf('\t', start, length) < 0)
            {
                slice = text.Substring(start, length);
                column += length;
            }
            else
            {
                // The layer has no tab stops of its own: tabs become spaces up to the next
                // tab stop, like the monospace text box shows them.
                var builder = new StringBuilder(length + SyntaxTabWidth);
                for (int i = start; i < end; i++)
                {
                    char c = text[i];
                    if (c == '\t')
                    {
                        int spaces = SyntaxTabWidth - (column % SyntaxTabWidth);
                        builder.Append(' ', spaces);
                        column += spaces;
                    }
                    else
                    {
                        builder.Append(c);
                        column++;
                    }
                }
                slice = builder.ToString();
            }

            var run = new Run { Text = slice };
            if (kind.HasValue && _syntaxBrushes.TryGetValue(kind.Value, out var brush))
            {
                run.Foreground = brush;
                // Comments are always italic; only the monochrome theme also bolds keywords.
                if (kind.Value == SyntaxKind.Comment)
                    run.FontStyle = Windows.UI.Text.FontStyle.Italic;
                else if (kind.Value == SyntaxKind.Keyword && (_syntaxPalette?.KeywordsBold ?? false))
                    run.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            }
            return run;
        }

        // Places the colored layer exactly over the text area of the TextBox and applies the
        // scroll offsets, so both show the same lines at the same place.
        private void SyncSyntaxLayerLayout()
        {
            if (!_syntaxLayerActive) return;
            try
            {
                var sv = _editorScrollViewer;
                if (sv is null) return;
                var view = sv.Content as FrameworkElement;
                if (view is null) return;

                SyntaxLayerText.FontFamily = Editor.FontFamily;
                SyntaxLayerText.FontSize = Editor.FontSize;
                if (SyntaxLayerText.TextWrapping != Editor.TextWrapping)
                    SyntaxLayerText.TextWrapping = Editor.TextWrapping;

                var origin = view.TransformToVisual(Editor).TransformPoint(new Point(0, 0));
                if (double.IsNaN(origin.X) || double.IsNaN(origin.Y)) return;
                SyntaxLayerText.Margin = new Thickness(Math.Max(0, origin.X), Math.Max(0, origin.Y), 0, 0);

                bool wrap = Editor.TextWrapping == TextWrapping.Wrap;
                double width = wrap ? view.ActualWidth : double.NaN;
                if (!double.IsNaN(width) && width > 0)
                {
                    if (Math.Abs(SyntaxLayerText.Width - width) > 0.5) SyntaxLayerText.Width = width;
                }
                else if (!double.IsNaN(SyntaxLayerText.Width))
                {
                    SyntaxLayerText.Width = double.NaN;
                }

                if (_syntaxTranslate is null)
                {
                    _syntaxTranslate = new TranslateTransform();
                    SyntaxLayerText.RenderTransform = _syntaxTranslate;
                }
                ApplySyntaxScroll(sv);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error aligning syntax layer: {ex.Message}");
            }
        }

        private void ApplySyntaxScroll(ScrollViewer sv)
        {
            if (_syntaxTranslate is null) return;
            _syntaxTranslate.X = -sv.HorizontalOffset;
            _syntaxTranslate.Y = -sv.VerticalOffset;
        }

        private void SyntaxLayerHost_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            SyntaxLayerHost.Clip = new RectangleGeometry
            {
                Rect = new Rect(0, 0, Math.Max(0, e.NewSize.Width), Math.Max(0, e.NewSize.Height)),
            };
        }

        private void EditorScrollViewer_ViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
        {
            if (!_syntaxLayerActive || _editorScrollViewer is null) return;
            ApplySyntaxScroll(_editorScrollViewer);
        }

        private void Editor_SizeChangedForSyntax(object sender, SizeChangedEventArgs e)
        {
            SyncSyntaxLayerLayout();
        }

        private void Editor_FontSizeChangedForSyntax(DependencyObject sender, DependencyProperty dp)
        {
            if (!_syntaxLayerActive) return;
            _syntaxLineHeight = 0;
            SyntaxLayerText.FontSize = Editor.FontSize;
            RefreshSyntaxHighlighting();
        }

        #endregion
    }
}
