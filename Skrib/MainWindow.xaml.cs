using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Windowing;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using Windows.Storage.AccessCache;
using WinRT.Interop;
using Windows.System;
using Windows.ApplicationModel.DataTransfer;

namespace Skrib
{
    public sealed partial class MainWindow : Window
    {
        private StorageFile? _currentFile;
        private bool _isDirty;
        // Text and format last loaded from disk or saved: the reference that tells whether the
        // document really has unsaved changes, so undoing back to it clears the modified mark.
        private string _diskText = string.Empty;
        private TextFileEncoding _diskEncoding = TextFileEncoding.Utf8NoBom;
        private LineEnding _diskLineEnding = LineEnding.CrLf;
        private bool _showMarkdownPreview;
        private readonly Dictionary<string, Brush?> _origEditorBgBrushes = new();
        private string _currentLang = "fr";
        private bool _isInitialized = false;
        private bool _suppressDirty;
        private bool _uiRefreshQueued;
        private MenuFlyoutItem? _contextUndo;
        private MenuFlyoutItem? _contextRedo;
        private MenuFlyoutItem? _contextCut;
        private MenuFlyoutItem? _contextCopy;
        private MenuFlyoutItem? _contextPaste;
        private MenuFlyoutItem? _contextPastePlain;
        private MenuFlyoutItem? _contextSelectAll;
        private bool? _settingsWideLayout;
        private bool? _settingsComboBoxesStacked;
        // Last snapped widths actually written below; re-writing the same GridLength
        // would still invalidate the grids and re-measure the page on every resize tick.
        private double? _settingsAboutWidth;
        private double? _settingsThemeComboWidth;
        private double? _settingsComboWidth;
        private bool _syncingLanguageSelection;
        private bool _languageDialogOpen;
        private bool _issueDialogOpen;
        private double? _titleMaxWidth;
        private ScrollViewer? _editorScrollViewer;
        private bool _closeConfirmed;
        private bool _closeDialogOpen;
        // Encoding of the currently open file, detected at open time and reused at
        // save time so an ANSI or UTF-16 file is not silently rewritten as UTF-8.
        private TextFileEncoding _currentFileEncoding = TextFileEncoding.Utf8NoBom;
        // Line-ending convention of the open file, detected at open time and re-applied at
        // save time: the TextBox normalises every break to CR, so writing Editor.Text raw
        // would turn an LF file into CRLF on the first save.
        private LineEnding _currentFileLineEnding = LineEnding.CrLf;
        // Draft of the document as it is edited, kept outside the document's folder so an
        // untitled note or a closed-without-saving document survives a crash.
        private readonly string _draftFolder = ApplicationData.Current.LocalFolder.Path;
        // Qualified: Windows.System (imported above) exposes a DispatcherQueueTimer of its own.
        private Microsoft.UI.Dispatching.DispatcherQueueTimer? _draftTimer;
        private const int DraftIntervalSeconds = 5;
        // Timestamp of the version of the open file the editor holds, and the timer that
        // compares it with the disk to notice a rewrite by another program.
        private DateTime? _knownWriteTimeUtc;
        private Microsoft.UI.Dispatching.DispatcherQueueTimer? _externalChangeTimer;
        // Kill switch for the reload feature: "Keep my version" stops the bar from returning
        // while the file keeps the timestamp it was dismissed for.
        private DateTime? _externalChangeDismissedAt;
        // What the bar currently reports, so a language change can rebuild its sentence.
        private ExternalChange.Decision _externalChangeDecision = ExternalChange.Decision.Ignore;
        // Whether the current version (or the current absence) was dismissed by the user.
        private bool _externalChangeDismissed;
        // Vertical scroll the resume path asked for, applied once the editor is laid out.
        private double _pendingScrollOffset;
        private const int ExternalChangeCheckSeconds = 2;
        // Rejects files too large to edit smoothly in a plain TextBox (the re-wrap
        // and the caret scan are O(document)); 10 MB covers any realistic text note.
        private const long MaxOpenFileBytes = 10L * 1024 * 1024;
        private const int MaxOpenFileMb = 10;

        public MainWindow()
        {
            this.InitializeComponent();
            _tabs.Add(new DocumentTab());
            ConfigureCustomTitleBar();
            // Keeps the content tracking the window during a resize drag (budgeted
            // synchronous layout passes) and removes the black bands that flash at
            // the window edges (platform behavior, see ResizeHelper). The drag
            // callbacks pin the wrapping width in coarse steps for the duration:
            // re-wrapping the document for every intermediate size is the dominant
            // per-frame cost, while a fully pinned editor would float mid-window
            // with its border and the band color showing past its edge.
            ResizeHelper.Attach(
                WindowNative.GetWindowHandle(this),
                layoutTick: UpdateResizeLayoutTick,
                dragStarted: PinResizeWrapping,
                dragEnded: UnpinResizeWrapping);
            InitializeContextMenu();
            SetMinimumWindowSize();
            RestoreWindowPlacement();
            SetWindowIcon();
            RegisterWindowClosing();
            RegisterFileDrop();
            ApplySavedTheme();
            ApplySavedBackdrop();
            ApplySavedLanguage();
            ApplySavedWordWrap();
            ApplySavedSpellCheck();
            ApplySavedEditorFontSize();
            ApplySavedEditorBg();
            Editor.SizeChanged += Editor_SizeChangedForSyntax;
            Editor.RegisterPropertyChangedCallback(Control.FontSizeProperty, Editor_FontSizeChangedForSyntax);
            ApplySavedSyntaxSettings();
            UpdateAboutVersion();
            UpdateCaretInfo();
            UpdateFormatText();
            UpdateWordWrapState();
            Editor.Loaded += Editor_Loaded;
            StartDraftTimer();
            StartExternalChangeTimer();
            _isInitialized = true;
        }

        // Pins the wrapping width of the visible content (editor or Markdown
        // preview) in coarse steps while a resize drag lasts (see
        // ResizeHelper.Attach). A wrapping re-layout for every intermediate size is
        // the dominant per-frame cost during a drag, but a fully pinned editor
        // floats mid-window with its border and the band color showing past its
        // edge — hence the step: the editor re-wraps once per step and stays
        // within half a step of the window edge, close enough that neither is
        // visible. Both bounds are pinned, plus the alignment: Width alone would
        // center the element in its slot (explicit size + Stretch centers), and
        // MaxWidth alone would let the window shrink past the pin and re-wrap
        // anyway. The settle pass at drag end re-wraps the document exactly once.
        private const double ResizeWrapStepPx = 32;
        private FrameworkElement? _resizePinnedWrap;
        private double _resizePinnedWidth;

        private void PinResizeWrapping()
        {
            var target = _showMarkdownPreview ? (FrameworkElement?)MarkdownPreviewHost : (FrameworkElement?)Editor;
            if (target is null || target.Visibility != Visibility.Visible) return;
            double width = target.ActualWidth;
            if (double.IsNaN(width) || width <= 0) return;
            // Pinned exactly at the current width so a pure window move (which
            // also enters the drag loop) never shifts the editor.
            _resizePinnedWrap = target;
            _resizePinnedWidth = width;
            target.HorizontalAlignment = HorizontalAlignment.Left;
            target.MinWidth = width;
            target.MaxWidth = width;
        }

        // Runs on each budgeted layout tick of a drag, before the layout pass.
        private void UpdateResizeLayoutTick()
        {
            UpdateResizeWrapPin();
            RootGrid.UpdateLayout();
        }

        private void UpdateResizeWrapPin()
        {
            if (_resizePinnedWrap is null) return;
            double slot = RootGrid.ActualWidth;
            if (double.IsNaN(slot) || slot <= 0) return;
            double stepped = _resizePinnedWidth + Math.Round((slot - _resizePinnedWidth) / ResizeWrapStepPx) * ResizeWrapStepPx;
            if (stepped == _resizePinnedWidth) return;
            _resizePinnedWidth = stepped;
            _resizePinnedWrap.MinWidth = stepped;
            _resizePinnedWrap.MaxWidth = stepped;
        }

        private void UnpinResizeWrapping()
        {
            if (_resizePinnedWrap is null) return;
            _resizePinnedWrap.MinWidth = 0;
            _resizePinnedWrap.MaxWidth = double.PositiveInfinity;
            // Both pinned targets default to Stretch and nothing else mutates it.
            _resizePinnedWrap.HorizontalAlignment = HorizontalAlignment.Stretch;
            _resizePinnedWrap = null;
        }

        // Smooth editor scrolling. The preview's ScrollViewer animates mouse-wheel
        // input, but the TextBox scrolls its inner ScrollViewer one line at a time
        // with no animation, which feels jerky. Relay wheel input (already handled
        // deeper in the TextBox) to that inner ScrollViewer through ChangeView,
        // whose animated path matches the preview's fluid scroll.
        private PointerEventHandler? _editorWheelHandler;

        private void Editor_Loaded(object sender, RoutedEventArgs e)
        {
            // Loaded can fire again when the editor re-enters the visual tree: rebind the
            // wheel relay to the current inner ScrollViewer instead of stacking handlers,
            // which would scroll twice per wheel notch.
            var sv = FindDescendant<ScrollViewer>(Editor);
            if (sv is null) return;

            if (_editorWheelHandler is null)
            {
                _editorWheelHandler = new PointerEventHandler(Editor_PointerWheelChanged);
            }
            Editor.RemoveHandler(UIElement.PointerWheelChangedEvent, _editorWheelHandler);
            Editor.AddHandler(UIElement.PointerWheelChangedEvent, _editorWheelHandler, true);

            _editorScrollViewer = sv;
            sv.ViewChanged -= EditorScrollViewer_ViewChanged;
            sv.ViewChanged += EditorScrollViewer_ViewChanged;
            UseArrowCursorOverScrollBars(Editor);
            // A resumed document asked for its scroll before this layout existed.
            ApplyPendingScroll();
            RefreshSyntaxHighlighting();
        }

        // Fraction of the raw wheel delta (±120 per notch) applied per tick,
        // so a single notch moves the editor less than the OS default.
        private const double EditorWheelScale = 0.5;

        private static bool IsShiftDown()
        {
            var state = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Shift);
            return (state & Windows.UI.Core.CoreVirtualKeyStates.Down) == Windows.UI.Core.CoreVirtualKeyStates.Down;
        }

        private void Editor_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
        {
            var props = e.GetCurrentPoint(Editor).Properties;
            // Ctrl+wheel zooms the editor text instead of scrolling.
            if (IsControlDown())
            {
                ZoomEditorFont(Editor.FontSize + (props.MouseWheelDelta > 0 ? 1 : -1));
                e.Handled = true;
                return;
            }

            var sv = _editorScrollViewer;
            if (sv is null) return;
            double delta = props.MouseWheelDelta * EditorWheelScale;

            // The TextBox's inner ScrollViewer has already applied its own wheel
            // step when this handler runs (handledEventsToo). Base the animated
            // target on the current offset every time: keeping an accumulated
            // target instead made it trail that native step during a fast burst,
            // and the next ChangeView pulled the view back (scroll rollback).
            if (IsShiftDown())
            {
                // Shift+wheel: horizontal, forward scrolls left (Windows convention).
                if (sv.ScrollableWidth <= 0) return;
                double target = Math.Clamp(sv.HorizontalOffset - delta, 0, sv.ScrollableWidth);
                sv.ChangeView(target, null, null, false);
            }
            else
            {
                if (sv.ScrollableHeight <= 0) return;
                double target = Math.Clamp(sv.VerticalOffset - delta, 0, sv.ScrollableHeight);
                sv.ChangeView(null, target, null, false);
            }
            e.Handled = true;
        }

        private static T? FindDescendant<T>(DependencyObject parent) where T : DependencyObject
        {
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T match) return match;
                var nested = FindDescendant<T>(child);
                if (nested is not null) return nested;
            }
            return null;
        }

        private static List<T> FindDescendants<T>(DependencyObject parent) where T : DependencyObject
        {
            var found = new List<T>();
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T match) found.Add(match);
                found.AddRange(FindDescendants<T>(child));
            }
            return found;
        }

        // Cached ProtectedCursor property (protected on UIElement, hence the reflection).
        private static readonly System.Reflection.PropertyInfo? ProtectedCursorProperty =
            typeof(UIElement).GetProperty("ProtectedCursor",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        // The TextBox paints the I-beam across its whole bounds, scrollbars included;
        // re-assert the standard arrow on the editor's scrollbars.
        private static void UseArrowCursorOverScrollBars(DependencyObject root)
        {
            foreach (var bar in FindDescendants<ScrollBar>(root))
            {
                try
                {
                    ProtectedCursorProperty?.SetValue(bar,
                        Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.Arrow));
                }
                catch (Exception ex)
                {
                    Debug.Write($"Error setting scrollbar cursor: {ex.Message}");
                }
            }
        }

        // Only the XAML title bar path hides the system title bar: ExtendsContentIntoTitleBar
        // on the window plus SetTitleBar on the custom bar. Setting AppWindow.TitleBar.
        // ExtendsContentIntoTitleBar as well mixes the two mechanisms and lets the DWM
        // title bar paint behind/above the custom one (the native bar reappears).
        private void ApplyCustomTitleBar()
        {
            this.ExtendsContentIntoTitleBar = true;
            this.SetTitleBar(AppTitleBar);
        }

        private void ConfigureCustomTitleBar()
        {
            ApplyCustomTitleBar();
            // A re-activation (restore from minimized, second instance handoff, a
            // presenter change) can drop the custom title bar and show the native one
            // back: re-assert it every time the window is activated.
            this.Activated += (s, e) => ApplyCustomTitleBar();
            if (this.Content is FrameworkElement root)
            {
                // Keeps caption buttons readable when the OS theme changes under the system theme mode.
                // Also re-asserts the editor background: opaque mode uses an explicit
                // theme-matching brush, so it must follow OS theme switches.
                root.ActualThemeChanged += (s, e) =>
                {
                    ApplyCustomTitleBar();
                    UpdateTitleBarButtons();
                    // Tab colours follow the theme: rebuild the items with the new palette.
                    _renderedTabLabels = null;
                    UpdateTabBar();
                    try { ApplyEditorBg(EditorBgToggle != null && EditorBgToggle.IsOn, save: false); } catch (Exception ex)
                    {
                        Debug.Write($"Error in theme change handler: {ex.Message}");
                    }
                    RefreshSyntaxHighlighting();
                    if (_showMarkdownPreview)
                    {
                        RenderMarkdownPreview();
                    }
                };
            }

            // The file name is centered across the whole title bar; clamp its width so
            // a long name trims (with its ellipsis) instead of running into the brand
            // on the left or the caption buttons (~141 px) on the right. The 8 px step
            // keeps a drag-resize from re-invalidating the title layout on every pixel
            // (same technique as the settings column widths).
            RootGrid.SizeChanged += (s, e) =>
            {
                double maxWidth = Math.Floor(Math.Max(0, e.NewSize.Width - 230) / 8) * 8;
                if (_titleMaxWidth != maxWidth)
                {
                    _titleMaxWidth = maxWidth;
                    WindowTitleStatus.MaxWidth = maxWidth;
                }
                if (_languageDialogOpen)
                {
                    UpdateLanguageDialogSize(e.NewSize.Width, e.NewSize.Height);
                }
            };

            UpdateTitleBarButtons();
        }

        // Adapts caption button hover colors so they stay visible in both light and dark themes.
        private void UpdateTitleBarButtons()
        {
            var hwnd = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
            var appWindow = AppWindow.GetFromWindowId(windowId);
            if (appWindow == null)
            {
                return;
            }

            // Do not touch titleBarCtrl.ExtendsContentIntoTitleBar here: the window-level
            // ExtendsContentIntoTitleBar in ApplyCustomTitleBar owns the title bar mode.
            var titleBarCtrl = appWindow.TitleBar;
            titleBarCtrl.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBarCtrl.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;

            bool isLight = true;
            if (this.Content is FrameworkElement root)
            {
                isLight = root.ActualTheme != ElementTheme.Dark;
            }

            // Keeps the DWM sheet behind the content (ResizeHelper) in the app theme
            // rather than following the system-registry theme.
            ResizeHelper.SetDarkSheet(hwnd, !isLight);
            // The strip painted during a resize takes the editor background color so
            // it blends with the largest surface of the window.
            ResizeHelper.SetBandColor(GetOpaqueEditorColor());

            if (isLight)
            {
                // Explicit glyph colors: with a transparent button background the
                // default glyphs can be near-invisible in light mode.
                titleBarCtrl.ButtonForegroundColor = Microsoft.UI.Colors.Black;
                titleBarCtrl.ButtonInactiveForegroundColor = Microsoft.UI.Colors.Gray;
                titleBarCtrl.ButtonHoverBackgroundColor = Windows.UI.Color.FromArgb(20, 0, 0, 0);
                titleBarCtrl.ButtonPressedBackgroundColor = Windows.UI.Color.FromArgb(35, 0, 0, 0);
                titleBarCtrl.ButtonHoverForegroundColor = Microsoft.UI.Colors.Black;
                titleBarCtrl.ButtonPressedForegroundColor = Microsoft.UI.Colors.Black;
            }
            else
            {
                titleBarCtrl.ButtonForegroundColor = Microsoft.UI.Colors.White;
                titleBarCtrl.ButtonInactiveForegroundColor = Microsoft.UI.Colors.Gray;
                titleBarCtrl.ButtonHoverBackgroundColor = Windows.UI.Color.FromArgb(40, 255, 255, 255);
                titleBarCtrl.ButtonPressedBackgroundColor = Windows.UI.Color.FromArgb(60, 255, 255, 255);
                titleBarCtrl.ButtonHoverForegroundColor = Microsoft.UI.Colors.White;
                titleBarCtrl.ButtonPressedForegroundColor = Microsoft.UI.Colors.White;
            }
        }

        private void InitializeContextMenu()
        {
            _contextUndo = new MenuFlyoutItem { Text = "Annuler", Icon = new SymbolIcon(Symbol.Undo), Tag = "undo" };
            _contextUndo.Click += Undo_Click;

            _contextRedo = new MenuFlyoutItem { Text = "Rétablir", Icon = new SymbolIcon(Symbol.Redo), Tag = "redo" };
            _contextRedo.Click += Redo_Click;

            _contextCut = new MenuFlyoutItem { Text = "Couper", Icon = new SymbolIcon(Symbol.Cut), Tag = "cut" };
            _contextCut.Click += Cut_Click;

            _contextCopy = new MenuFlyoutItem { Text = "Copier", Icon = new SymbolIcon(Symbol.Copy), Tag = "copy" };
            _contextCopy.Click += Copy_Click;

            _contextPaste = new MenuFlyoutItem { Text = "Coller", Icon = new SymbolIcon(Symbol.Paste), Tag = "paste" };
            _contextPaste.Click += Paste_Click;

            _contextPastePlain = new MenuFlyoutItem { Text = "Coller sans mise en forme", Icon = new SymbolIcon(Symbol.Paste), Tag = "paste-plain" };
            _contextPastePlain.Click += PastePlain_Click;

            _contextSelectAll = new MenuFlyoutItem { Text = "Tout sélectionner", Icon = new SymbolIcon(Symbol.SelectAll), Tag = "select-all" };
            _contextSelectAll.Click += SelectAll_Click;

            var flyout = new MenuFlyout();
            flyout.Items.Add(_contextUndo);
            flyout.Items.Add(_contextRedo);
            flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(_contextCut);
            flyout.Items.Add(_contextCopy);
            flyout.Items.Add(_contextPaste);
            flyout.Items.Add(_contextPastePlain);
            flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(_contextSelectAll);
            Editor.ContextFlyout = flyout;
        }

        private void SetMinimumWindowSize()
        {
            var hwnd = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
            var appWindow = AppWindow.GetFromWindowId(windowId);
            if (appWindow?.Presenter is OverlappedPresenter presenter)
            {
                presenter.PreferredMinimumWidth = 600;
                presenter.PreferredMinimumHeight = 450;
            }
        }

        #region Window Placement

        // Reopens the window as it was closed: size, position and maximized state. The size
        // and position are fitted to the display the window lands on, so a geometry saved on
        // a bigger screen stays fully visible; a missing or unusable setting keeps the
        // default window.
        private void RestoreWindowPlacement()
        {
            var appWindow = GetAppWindow();
            if (appWindow is null || appWindow.Presenter is not OverlappedPresenter presenter)
            {
                return;
            }

            WindowPlacement.Placement? placement = null;
            try
            {
                placement = WindowPlacement.Parse(ApplicationData.Current.LocalSettings.Values["WindowPlacement"] as string);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error loading the window placement: {ex.Message}");
            }
            if (placement is null) return;

            try
            {
                // GetFromPoint picks the display the window will actually land on: the one
                // under the remembered top-left corner, not the one holding most of it.
                var displayArea = DisplayArea.GetFromPoint(
                    new Windows.Graphics.PointInt32(placement.X, placement.Y),
                    DisplayAreaFallback.Nearest);
                var work = displayArea.WorkArea;
                var (width, height) = WindowPlacement.FitToWorkArea(placement.Width, placement.Height, work.Width, work.Height);
                var (x, y) = WindowPlacement.FitPosition(placement.X, placement.Y, width, height,
                    work.X, work.Y, work.Width, work.Height);
                appWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, width, height));
                if (placement.IsMaximized)
                {
                    presenter.Maximize();
                }
            }
            catch (Exception ex)
            {
                // A geometry that cannot be applied leaves the default window in place.
                Debug.Write($"Error restoring the window placement: {ex.Message}");
            }
        }

        // Records the geometry the window is closed with. GetWindowPlacement reports the
        // normal (restore) bounds even while maximized, so maximizing and closing remembers
        // both the maximized state and the size to go back to.
        private void SaveWindowPlacement()
        {
            try
            {
                var appWindow = GetAppWindow();
                if (appWindow is null) return;
                bool maximized = appWindow.Presenter is OverlappedPresenter presenter && presenter.State == OverlappedPresenterState.Maximized;
                if (!NativeWindow.TryGetPlacement(WindowNative.GetWindowHandle(this), out var placement)) return;

                var rect = placement.NormalPosition;
                var saved = new WindowPlacement.Placement(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top, maximized);
                if (!WindowPlacement.IsUsable(saved)) return;
                ApplicationData.Current.LocalSettings.Values["WindowPlacement"] = WindowPlacement.ToJson(saved);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error saving the window placement: {ex.Message}");
            }
        }

        private AppWindow? GetAppWindow()
        {
            try
            {
                var hwnd = WindowNative.GetWindowHandle(this);
                return AppWindow.GetFromWindowId(Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd));
            }
            catch (Exception ex)
            {
                Debug.Write($"Error resolving the app window: {ex.Message}");
                return null;
            }
        }

        #endregion

        // Uses only AppWindow.SetIcon (no user32 P/Invoke, no icon handle leak).
        private void SetWindowIcon()
        {
            try
            {
                var hwnd = WindowNative.GetWindowHandle(this);
                var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
                var appWindow = AppWindow.GetFromWindowId(windowId);

                string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
                if (!File.Exists(iconPath))
                {
                    try
                    {
                        iconPath = Path.Combine(Windows.ApplicationModel.Package.Current.InstalledLocation.Path, "Assets", "app.ico");
                    }
                    catch (Exception) { // Log would be added here in production
                    }
                }

                if (File.Exists(iconPath) && appWindow != null)
                {
                    try
                    {
                        appWindow.SetIcon(iconPath);
                    }
                    catch (Exception ex)
                    {
                        // Log error details for debugging: Console.WriteLine(ex.ToString());
                        Debug.Write($"Error setting window icon: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                // Log root cause for debugging
                Debug.Write($"Error in SetWindowIcon: {ex.Message}");
            }
        }

        // Intercepts the window close (title bar X, Alt+F4, taskbar close) so unsaved
        // changes get the same save prompt as the File menu Exit/New/Open paths.
        private void RegisterWindowClosing()
        {
            var hwnd = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
            var appWindow = AppWindow.GetFromWindowId(windowId);
            if (appWindow != null)
            {
                appWindow.Closing += AppWindow_Closing;
            }
        }

        // The Closing event is not awaitable: cancel it synchronously, run the save
        // prompt, then close for real once confirmed. The flags keep a second close
        // event (fires again when Close() runs, or when the user closes during the
        // prompt) from opening a second dialog or cancelling the confirmed close.
        private async void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
        {
            // The geometry and the caret are recorded first, before any prompt can change (or
            // stop) the close: the way the window is closed is what the next launch reopens.
            SaveWindowPlacement();
            SaveSessionPosition();

            if (_closeConfirmed) return;
            CaptureActiveTab();
            if (!AnyTabDirty()) return;

            args.Cancel = true;
            if (_closeDialogOpen) return;
            _closeDialogOpen = true;
            bool proceed;
            try
            {
                proceed = await ConfirmCloseAllTabsAsync();
            }
            catch (Exception ex)
            {
                // A failed save must never close the window with changes lost.
                Debug.Write($"Error saving on window close: {ex.Message}");
                proceed = false;
            }
            finally
            {
                _closeDialogOpen = false;
            }

            if (!proceed) return;
            // Every prompt passed and the starting tab is shown again: record where it was.
            SaveWindowPlacement();
            SaveSessionPosition();
            _closeConfirmed = true;
            Close();
        }

        private void UpdateAboutVersion()
        {
            AboutDesc.Text = S("about.version") + " " + GetVersionString();
        }

        #region Settings Page Navigation

        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            MainView.Visibility = Visibility.Collapsed;
            SettingsView.Visibility = Visibility.Visible;
            _ = DispatcherQueue.TryEnqueue(() => UpdateSettingsLayout(SettingsBody.ActualWidth - 40));
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            CloseSettings();
        }

        private void CloseSettings()
        {
            SettingsView.Visibility = Visibility.Collapsed;
            MainView.Visibility = Visibility.Visible;
        }

        private void RootGrid_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            // The palette owns the keyboard while it is open: Escape closes it and the
            // editor shortcuts (Ctrl+A, Ctrl+G, F5...) stay inert behind it.
            if (IsCommandPaletteOpen)
            {
                if (e.Key == VirtualKey.Escape) CloseCommandPalette();
                return;
            }
            if (e.Key == VirtualKey.Escape && SettingsView.Visibility == Visibility.Visible)
            {
                CloseSettings();
                e.Handled = true;
                return;
            }
            if (e.Key == VirtualKey.Escape && SearchBar.Visibility == Visibility.Visible)
            {
                CloseSearch();
                e.Handled = true;
                return;
            }
            // Ctrl+A while previewing selects the whole rendered document.
            if (_showMarkdownPreview && e.Key == VirtualKey.A && IsControlDown())
            {
                SelectAllInPreview();
                e.Handled = true;
                return;
            }
            // Ctrl+G: the menu item shows the hint, this runs it. Ignored while previewing,
            // where the caret belongs to a hidden editor.
            if (e.Key == VirtualKey.G && IsControlDown() && !_showMarkdownPreview && !IsSearchFieldFocused())
            {
                GoToLine();
                e.Handled = true;
                return;
            }
            // F5 in the editor inserts the date and time, as Windows Notepad does.
            if (e.Key == VirtualKey.F5 && !_showMarkdownPreview && !IsSearchFieldFocused())
            {
                InsertTimeDate();
                e.Handled = true;
            }
        }

        // Ctrl+Shift+V pastes the clipboard text alone, without the formatting a browser
        // or Word brings with it. It runs on PreviewKeyDown so the key is handled before
        // the editor's own Ctrl+Shift+V paste, which would otherwise paste a second time.
        // The menu accelerator is display-only (DisplayOnlyAccelerator_Invoked).
        private void RootGrid_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            // Ctrl+Shift+P opens (or closes) the command palette from anywhere in the window.
            if (e.Key == VirtualKey.P && IsControlDown() && IsShiftDown())
            {
                e.Handled = true;
                ToggleCommandPalette();
                return;
            }
            if (e.Key == VirtualKey.V && IsControlDown() && IsShiftDown())
            {
                e.Handled = true;
                if (!_showMarkdownPreview && !IsSearchFieldFocused())
                {
                    _ = PasteWithoutFormattingAsync();
                }
                return;
            }
            // Ctrl+Tab / Ctrl+Shift+Tab cycle through the open tabs.
            if (e.Key == VirtualKey.Tab && IsControlDown() && _tabs.Count > 1
                && SettingsView.Visibility != Visibility.Visible)
            {
                e.Handled = true;
                SwitchRelativeTab(IsShiftDown() ? -1 : 1);
            }
        }

        // The search bar's fields are plain TextBoxes: Ctrl+G there would fight the field's own
        // editing, and the command targets the editor anyway.
        private bool IsSearchFieldFocused()
        {
            object? focused = this.Content?.XamlRoot is XamlRoot root
                ? FocusManager.GetFocusedElement(root)
                : null;
            return ReferenceEquals(focused, SearchTextBox) || ReferenceEquals(focused, ReplaceTextBox);
        }

        private static bool IsControlDown()
        {
            return Microsoft.UI.Input.InputKeyboardSource
                .GetKeyStateForCurrentThread(VirtualKey.Control)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        }

        // Keeps the settings page usable at every window size:
        // - wide: main column and "About" column side by side;
        // - medium: "About" moves below the main column;
        // - narrow: dropdowns also move below their labels and stretch to the card width.
        private void SettingsBody_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateSettingsLayout(SettingsBody.ActualWidth - 40);
        }

        private void SettingsBody_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateSettingsLayout(e.NewSize.Width - 40);
        }

        // Moves the About column between the fixed host (wide) and the scroll flow (narrow).
        private void MoveAboutColumn(bool wide)
        {
            var target = wide ? SettingsAboutFixedHost : SettingsAboutFlowHost;
            if (SettingsAboutColumn.Parent == target) return;
            if (SettingsAboutColumn.Parent is Panel current) current.Children.Remove(SettingsAboutColumn);
            target.Children.Add(SettingsAboutColumn);
        }

        private void UpdateSettingsLayout(double width)
        {
            if (double.IsNaN(width) || width <= 0)
            {
                return;
            }

            bool isWide = width >= 900;
            bool stackComboBoxes = width < 560;

            double aboutWidth = 0;
            if (isWide)
            {
                // Scale the "About" column continuously with the window instead of
                // snapping between breakpoints, so dragging the window stays fluid.
                // The 8 px step keeps a drag-resize from relaying out on every pixel.
                aboutWidth = Math.Clamp(Math.Round(width * 0.30 / 8) * 8, 280, 340);
                if (_settingsAboutWidth != aboutWidth)
                {
                    _settingsAboutWidth = aboutWidth;
                    AboutColumn.Width = new GridLength(aboutWidth);
                }
            }

            if (_settingsWideLayout != isWide)
            {
                _settingsWideLayout = isWide;
                MoveAboutColumn(isWide);
                if (isWide)
                {
                    SettingsContentPadding.Padding = new Thickness(20, 0, 24, 28);
                    SettingsContentGrid.RowSpacing = 0;
                }
                else
                {
                    // Forces a rewrite when the page goes wide again (Width was 0 here).
                    _settingsAboutWidth = null;
                    AboutColumn.Width = new GridLength(0);
                    SettingsContentPadding.Padding = new Thickness(20, 0, 20, 28);
                    SettingsContentGrid.RowSpacing = 24;
                }
            }

            // The dropdowns shrink with the card and only move below the labels
            // when there is no longer enough room to keep them inline.
            double mainWidth = isWide ? width - aboutWidth - 24 : width;
            // Same 8 px step: fewer real width changes during a drag-resize.
            double themeWidth = Math.Clamp(Math.Round(mainWidth * 0.38 / 8) * 8, 220, 280);
            double comboWidth = Math.Clamp(Math.Round(mainWidth * 0.32 / 8) * 8, 200, 240);

            if (_settingsComboBoxesStacked != stackComboBoxes)
            {
                _settingsComboBoxesStacked = stackComboBoxes;
                // Forces a rewrite when the dropdowns leave the stacked layout
                // (their Width is NaN while stacked).
                _settingsThemeComboWidth = null;
                _settingsComboWidth = null;
                ApplySettingsControlLayout(ThemeComboBox, stackComboBoxes);
                ApplySettingsControlLayout(BackdropComboBox, stackComboBoxes);
                ApplySettingsControlLayout(LangButton, stackComboBoxes);
                ApplySettingsControlLayout(SyntaxThemeComboBox, stackComboBoxes);
                ApplySettingsControlLayout(SyntaxLanguageComboBox, stackComboBoxes);
                ApplySettingsControlLayout(SyntaxIgnoredBox, stackComboBoxes);
            }

            if (!stackComboBoxes)
            {
                if (_settingsThemeComboWidth != themeWidth)
                {
                    _settingsThemeComboWidth = themeWidth;
                    ThemeComboBox.Width = themeWidth;
                }
                if (_settingsComboWidth != comboWidth)
                {
                    _settingsComboWidth = comboWidth;
                    BackdropComboBox.Width = comboWidth;
                    LangButton.Width = comboWidth;
                    SyntaxThemeComboBox.Width = comboWidth;
                    SyntaxLanguageComboBox.Width = comboWidth;
                    SyntaxIgnoredBox.Width = comboWidth;
                }
            }
        }

        private static void ApplySettingsControlLayout(FrameworkElement control, bool stacked)
        {
            if (stacked)
            {
                Grid.SetRow(control, 1);
                Grid.SetColumn(control, 0);
                Grid.SetColumnSpan(control, 3);
                control.Width = double.NaN;
                control.HorizontalAlignment = HorizontalAlignment.Stretch;
                control.Margin = new Thickness(0, 8, 0, 0);
            }
            else
            {
                Grid.SetRow(control, 0);
                Grid.SetColumn(control, 2);
                Grid.SetColumnSpan(control, 1);
                control.HorizontalAlignment = HorizontalAlignment.Right;
                control.Margin = new Thickness(0);
            }
        }

        #endregion

        #region Theme Management

        private void ApplySavedTheme()
        {
            var theme = LoadTheme();
            ApplyTheme(theme, save: false);
            switch (theme)
            {
                case ElementTheme.Light:
                    ThemeComboBox.SelectedIndex = 0;
                    break;
                case ElementTheme.Dark:
                    ThemeComboBox.SelectedIndex = 1;
                    break;
                default:
                    ThemeComboBox.SelectedIndex = 2;
                    break;
            }
        }

        private static ElementTheme LoadTheme()
        {
            try
            {
                var v = ApplicationData.Current.LocalSettings.Values["AppTheme"] as string;
                // IsDefined rejects numeric strings like "3" that TryParse alone accepts
                // and that would set an undefined ElementTheme at startup.
                if (Enum.TryParse(v, out ElementTheme t) && Enum.IsDefined(t)) return t;
            }
            catch (Exception ex)
            {
                Debug.Write($"Error loading theme: {ex.Message}");
            }
            return ElementTheme.Default;
        }

        private void ApplyTheme(ElementTheme theme, bool save = true)
        {
            if (this.Content is FrameworkElement root)
            {
                root.RequestedTheme = theme;
            }
            if (save)
            {
                try
                {
                    ApplicationData.Current.LocalSettings.Values["AppTheme"] = theme.ToString();
                }
                catch (Exception ex)
                {
                    // Log error details for debugging: Console.WriteLine(ex.ToString());
                    Debug.Write($"Error saving theme: {ex.Message}");
                }
            }
            UpdateTitleBarButtons();
            // A theme switch re-resolves TextBox brushes: re-assert the transparent editor mode.
            try
            {
                ApplyEditorBg(EditorBgToggle != null && EditorBgToggle.IsOn, save: false);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error applying editor bg after theme change: {ex.Message}");
            }
            RefreshSyntaxHighlighting();
        }

        private void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized) return;
            if (ThemeComboBox.SelectedItem is ComboBoxItem item &&
                item.Tag is string tag)
            {
                try
                {
                    if (!Enum.TryParse(tag, out ElementTheme theme))
                    {
                        Debug.Write($"Unknown theme tag: {tag}");
                        return;
                    }
                    ApplyTheme(theme);
                }
                catch (Exception ex)
                {
                    Debug.Write($"Error parsing theme: {ex.Message}");
                }
            }
        }

        #endregion

        #region Backdrop Management

        private void ApplySavedBackdrop()
        {
            var backdrop = LoadBackdrop();
            ApplyBackdrop(backdrop, save: false);
            BackdropComboBox.SelectedIndex = (backdrop == "Acrylic") ? 1 : 0;
        }

        private static string LoadBackdrop()
        {
            try
            {
                var v = ApplicationData.Current.LocalSettings.Values["AppBackdrop"] as string;
                if (v == "Acrylic") return "Acrylic";
            }
            catch (Exception ex)
            {
                Debug.Write($"Error loading backdrop: {ex.Message}");
            }
            return SettingsDefaults.Backdrop;
        }

        // Switches the window backdrop at runtime (Mica default, like Windows Notepad).
        private void ApplyBackdrop(string backdrop, bool save = true)
        {
            if (backdrop == "Acrylic")
                SystemBackdrop = new Microsoft.UI.Xaml.Media.DesktopAcrylicBackdrop();
            else
                SystemBackdrop = new Microsoft.UI.Xaml.Media.MicaBackdrop();
            if (save)
            {
                try
                {
                    ApplicationData.Current.LocalSettings.Values["AppBackdrop"] = backdrop;
                }
                catch (Exception ex)
                {
                    Debug.Write($"Error saving backdrop: {ex.Message}");
                }
            }
        }

        private void BackdropComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized) return;
            if (BackdropComboBox.SelectedItem is ComboBoxItem item &&
                item.Tag is string backdrop)
            {
                ApplyBackdrop(backdrop);
            }
        }

        #endregion

        #region Language Management

        // Returns the localized string matching the active language, from the UiStrings
        // table (stable id + one translation per supported language).
        private string S(string id)
        {
            return UiStrings.Get(_currentLang, id);
        }

        // Name of the active language, in the active language, shown in the button and popup.
        private string GetActiveLanguageLabel()
        {
            return S(_currentLang == LanguageHelper.English ? "settings.lang.en"
                : _currentLang == LanguageHelper.Spanish ? "settings.lang.es"
                : _currentLang == LanguageHelper.German ? "settings.lang.de"
                : _currentLang == LanguageHelper.Portuguese ? "settings.lang.pt"
                : _currentLang == LanguageHelper.Japanese ? "settings.lang.ja"
                : _currentLang == LanguageHelper.Korean ? "settings.lang.ko"
                : _currentLang == LanguageHelper.SimplifiedChinese ? "settings.lang.zh-CN"
                : "settings.lang.fr");
        }

        private void ApplySavedLanguage()
        {
            var mode = LoadLanguage();
            ApplyLanguage(mode, save: false);
            SyncLanguageSelection(mode);
        }

        // Mirrors the saved mode into the popup radio buttons without re-applying the language.
        private void SyncLanguageSelection(string mode)
        {
            string tag = LanguageHelper.NormalizeMode(mode);
            _syncingLanguageSelection = true;
            try
            {
                LangFrOption.IsChecked = tag == LanguageHelper.French;
                LangEsOption.IsChecked = tag == LanguageHelper.Spanish;
                LangEnOption.IsChecked = tag == LanguageHelper.English;
                LangDeOption.IsChecked = tag == LanguageHelper.German;
                LangPtOption.IsChecked = tag == LanguageHelper.Portuguese;
                LangJaOption.IsChecked = tag == LanguageHelper.Japanese;
                LangKoOption.IsChecked = tag == LanguageHelper.Korean;
                LangZhCNOption.IsChecked = tag == LanguageHelper.SimplifiedChinese;
                LangSystemOption.IsChecked = tag == LanguageHelper.SystemTag;
            }
            finally
            {
                _syncingLanguageSelection = false;
            }
        }

        private static string LoadLanguage()
        {
            try
            {
                var lang = ApplicationData.Current.LocalSettings.Values["AppLanguage"] as string;
                if (!string.IsNullOrEmpty(lang)) return lang;
            }
            catch (Exception ex)
            {
                Debug.Write($"Error loading language: {ex.Message}");
            }
            return LanguageHelper.SystemTag;
        }

        private async void LangButton_Click(object sender, RoutedEventArgs e)
        {
            if (this.Content?.XamlRoot == null || _languageDialogOpen) return;
            _languageDialogOpen = true;
            try
            {
                LanguageDialog.XamlRoot = this.Content.XamlRoot;
                // A ContentDialog follows the application theme, not the window's.
                LanguageDialog.RequestedTheme = LoadTheme();
                UpdateLanguageDialogSize(RootGrid.ActualWidth, RootGrid.ActualHeight);
                LanguageDialog.CloseButtonText = S("dialog.close");
                LanguageDialogTitle.Text = S("settings.language.title");
                LanguageDialogDesc.Text = S("settings.language.desc");
                LanguageDialogCurrentText.Text = string.Format(S("settings.language.current"), GetActiveLanguageLabel());
                SyncLanguageSelection(LoadLanguage());
                await LanguageDialog.ShowAsync();
            }
            catch (Exception ex)
            {
                Debug.Write($"Error showing language dialog: {ex.Message}");
            }
            finally
            {
                _languageDialogOpen = false;
            }
        }

        // Keeps the popup inside the window on narrow or short windows (and at high display scaling).
        // Header, dialog padding and the close button take about 188 px of the window height.
        private void UpdateLanguageDialogSize(double windowWidth, double windowHeight)
        {
            if (double.IsNaN(windowWidth) || windowWidth <= 0) return;
            LanguageDialogRoot.Width = Math.Clamp(windowWidth - 96, 240, 400);
            if (double.IsNaN(windowHeight) || windowHeight <= 0) return;
            LanguageOptionsScroller.MaxHeight = Math.Max(96, windowHeight - 188);
        }

        private void LangOption_Checked(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized || _syncingLanguageSelection) return;
            if (sender is RadioButton option && option.Tag is string lang)
            {
                try
                {
                    ApplyLanguage(lang);
                }
                catch (Exception ex)
                {
                    Debug.Write($"Error applying language: {ex.Message}");
                }
            }
        }

        // Resolves the OS UI language; falls back to English when unsupported.
        private static string ResolveSystemLanguage()
        {
            try
            {
                return LanguageHelper.ResolveSystemLanguage(CultureInfo.CurrentUICulture.Name);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error resolving system language: {ex.Message}");
            }
            return LanguageHelper.English;
        }

        private void ApplyLanguage(string lang, bool save = true)
        {
            string mode = LanguageHelper.NormalizeMode(lang);
            _currentLang = (mode == LanguageHelper.SystemTag) ? ResolveSystemLanguage() : mode;
            if (save)
            {
                try
                {
                    ApplicationData.Current.LocalSettings.Values["AppLanguage"] = mode;
                }
                catch (Exception ex)
                {
                    Debug.Write($"Error saving language: {ex.Message}");
                }
            }

            MenuFile.Title = S("menu.file");
            MenuNew.Text = S("menu.new");
            MenuOpen.Text = S("menu.open");
            MenuRecent.Text = S("recent.title");
            MenuSave.Text = S("menu.save");
            MenuSaveAs.Text = S("menu.saveAs");
            MenuRestoreBackup.Text = S("menu.restoreBackup");
            MenuCloseTab.Text = S("menu.closeTab");
            ToolTipService.SetToolTip(NewTabButton, S("tab.new"));
            AutomationProperties.SetName(NewTabButton, S("tab.new"));

            MenuEdit.Title = S("menu.edit");
            MenuUndo.Text = S("menu.undo");
            MenuRedo.Text = S("menu.redo");
            MenuCut.Text = S("menu.cut");
            MenuCopy.Text = S("menu.copy");
            MenuPaste.Text = S("menu.paste");
            MenuPastePlain.Text = S("menu.pastePlain");
            MenuSelectAll.Text = S("menu.selectAll");
            MenuView.Title = S("menu.view");
            MenuZoomIn.Text = S("menu.zoomIn");
            MenuZoomOut.Text = S("menu.zoomOut");
            MenuZoomReset.Text = S("menu.zoomReset");
            MenuPreview.Text = S("menu.preview");
            MenuNextTab.Text = S("menu.nextTab");
            MenuPrevTab.Text = S("menu.prevTab");
            ToolTipService.SetToolTip(PreviewToggleButton, S("menu.preview"));

            if (_contextUndo != null) _contextUndo.Text = S("menu.undo");
            if (_contextRedo != null) _contextRedo.Text = S("menu.redo");
            if (_contextCut != null) _contextCut.Text = S("menu.cut");
            if (_contextCopy != null) _contextCopy.Text = S("menu.copy");
            if (_contextPaste != null) _contextPaste.Text = S("menu.paste");
            if (_contextPastePlain != null) _contextPastePlain.Text = S("menu.pastePlain");
            if (_contextSelectAll != null) _contextSelectAll.Text = S("menu.selectAll");

            MenuSearch.Text = S("menu.search");
            MenuReplace.Text = S("menu.replace");
            MenuGoToLine.Text = S("menu.goToLine");
            MenuTimeDate.Text = S("menu.timeDate");
            ReplaceButton.Content = S("search.replaceButton");
            ReplaceAllButton.Content = S("search.replaceAll");
            SearchTextBox.PlaceholderText = S("search.findPlaceholder");
            ReplaceTextBox.PlaceholderText = S("search.replacePlaceholder");
            ToolTipService.SetToolTip(SearchNextButton, S("search.next"));
            ToolTipService.SetToolTip(SearchPreviousButton, S("search.previous"));
            ToolTipService.SetToolTip(SearchCloseButton, S("search.close"));

            ToolTipService.SetToolTip(SettingsButton, S("settings.title"));
            ToolTipService.SetToolTip(BackButton, S("settings.back"));
            ToolTipService.SetToolTip(CommandPaletteButton, S("palette.title"));
            AutomationProperties.SetName(CommandPaletteButton, S("palette.title"));
            AutomationProperties.SetName(CommandPaletteSearch, S("palette.search"));
            CommandPaletteSearch.PlaceholderText = S("palette.placeholder");
            AutomationProperties.SetHelpText(CommandPaletteSearch, S("palette.placeholder"));
            CommandPaletteEmptyText.Text = S("palette.noResults");
            AutomationProperties.SetName(CommandPaletteList, S("palette.title"));
            // Icon-only buttons: a screen reader announces the name, not the tooltip.
            AutomationProperties.SetName(PreviewToggleButton, S("menu.preview"));
            AutomationProperties.SetName(SettingsButton, S("settings.title"));
            AutomationProperties.SetName(SearchNextButton, S("search.next"));
            AutomationProperties.SetName(SearchPreviousButton, S("search.previous"));
            AutomationProperties.SetName(SearchCloseButton, S("search.close"));
            AutomationProperties.SetName(BackButton, S("settings.back"));
            SettingsTitleText.Text = S("settings.title");

            SectionAppearanceTitle.Text = S("settings.section.appearance");
            ThemeHeaderTitle.Text = S("settings.theme.title");
            ThemeHeaderDesc.Text = S("settings.theme.desc");
            ThemeLightComboText.Text = S("settings.theme.light");
            ThemeDarkComboText.Text = S("settings.theme.dark");
            ThemeSystemComboText.Text = S("settings.theme.system");
            BackdropHeaderTitle.Text = S("settings.backdrop.title");
            BackdropHeaderDesc.Text = S("settings.backdrop.desc");
            BackdropMicaComboText.Text = "Mica";
            BackdropAcrylicComboText.Text = S("settings.backdrop.acrylic");

            LangHeaderTitle.Text = S("settings.language.title");
            LangHeaderDesc.Text = S("settings.language.desc");
            LanguageDialog.CloseButtonText = S("dialog.close");
            LanguageDialogTitle.Text = S("settings.language.title");
            LanguageDialogDesc.Text = S("settings.language.desc");
            LangFrComboText.Text = S("settings.lang.fr");
            LangEsComboText.Text = S("settings.lang.es");
            LangEnComboText.Text = S("settings.lang.en");
            LangDeComboText.Text = S("settings.lang.de");
            LangPtComboText.Text = S("settings.lang.pt");
            LangJaComboText.Text = S("settings.lang.ja");
            LangKoComboText.Text = S("settings.lang.ko");
            LangZhCNComboText.Text = S("settings.lang.zh-CN");
            LangSystemComboText.Text = S("settings.lang.system");
            SyncLanguageSelection(mode);
            LangButtonText.Text = S("settings.language.change");
            LanguageDialogCurrentText.Text = string.Format(S("settings.language.current"), GetActiveLanguageLabel());
            AutomationProperties.SetName(LangButton, S("settings.language.change"));
            AutomationProperties.SetName(LangFrOption, S("settings.lang.fr"));
            AutomationProperties.SetName(LangEsOption, S("settings.lang.es"));
            AutomationProperties.SetName(LangEnOption, S("settings.lang.en"));
            AutomationProperties.SetName(LangDeOption, S("settings.lang.de"));
            AutomationProperties.SetName(LangPtOption, S("settings.lang.pt"));
            AutomationProperties.SetName(LangJaOption, S("settings.lang.ja"));
            AutomationProperties.SetName(LangKoOption, S("settings.lang.ko"));
            AutomationProperties.SetName(LangZhCNOption, S("settings.lang.zh-CN"));
            AutomationProperties.SetName(LangSystemOption, S("settings.lang.system"));

            SectionEditorTitle.Text = S("settings.section.editor");
            WordWrapTitle.Text = S("settings.wordWrap.title");
            WordWrapDesc.Text = S("settings.wordWrap.desc");
            SpellCheckTitle.Text = S("settings.spellCheck.title");
            SpellCheckDesc.Text = S("settings.spellCheck.desc");
            EditorBgTitle.Text = S("settings.editorBg.title");
            EditorBgDesc.Text = S("settings.editorBg.desc");
            AutomationProperties.SetName(WordWrapToggle, S("settings.wordWrap.title"));
            AutomationProperties.SetName(SpellCheckToggle, S("settings.spellCheck.title"));
            AutomationProperties.SetName(EditorBgToggle, S("settings.editorBg.title"));
            SectionSyntaxTitle.Text = S("syntax.section");
            SyntaxEnabledTitle.Text = S("syntax.enabled.title");
            SyntaxEnabledDesc.Text = S("syntax.enabled.desc");
            SyntaxThemeTitle.Text = S("syntax.theme.title");
            SyntaxThemeDesc.Text = S("syntax.theme.desc");
            SyntaxThemeSoftText.Text = S("syntax.theme.soft");
            SyntaxThemeVividText.Text = S("syntax.theme.vivid");
            SyntaxThemeMonoText.Text = S("syntax.theme.mono");
            SyntaxAutoTitle.Text = S("syntax.auto.title");
            SyntaxAutoDesc.Text = S("syntax.auto.desc");
            SyntaxLanguageTitle.Text = S("syntax.language.title");
            SyntaxLanguageDesc.Text = S("syntax.language.desc");
            SyntaxIgnoredTitle.Text = S("syntax.ignored.title");
            SyntaxIgnoredDesc.Text = S("syntax.ignored.desc");
            SyntaxIgnoredBox.PlaceholderText = S("syntax.ignored.placeholder");
            AutomationProperties.SetName(SyntaxToggle, S("syntax.enabled.title"));
            AutomationProperties.SetName(SyntaxAutoDetectToggle, S("syntax.auto.title"));
            AutomationProperties.SetName(SyntaxThemeComboBox, S("syntax.theme.title"));
            AutomationProperties.SetName(SyntaxLanguageComboBox, S("syntax.language.title"));
            AutomationProperties.SetName(SyntaxIgnoredBox, S("syntax.ignored.title"));
            UpdateSyntaxLanguageItems();

            // The editor welcome message is only visible while the document is empty.
            Editor.PlaceholderText = S("editor.placeholder");

            SectionAboutTitle.Text = S("settings.section.about");
            AboutTitle.Text = "Skrib";
            DirtyIndicatorText.Text = S("status.modified");
            ToolTipService.SetToolTip(DirtyIndicator, S("status.modifiedTip"));
            AutomationProperties.SetName(DirtyIndicatorText, S("status.modifiedTip"));
            // Icon-only buttons: tooltip and screen reader name carry the label.
            ToolTipService.SetToolTip(GitHubButton, "GitHub");
            AutomationProperties.SetName(GitHubButton, "GitHub");
            ToolTipService.SetToolTip(RateButton, S("about.rate"));
            AutomationProperties.SetName(RateButton, S("about.rate"));
            ToolTipService.SetToolTip(IssueButton, S("about.issue"));
            AutomationProperties.SetName(IssueButton, S("about.issue"));

            UpdateAboutVersion();
            // The tab labels (Untitled, close buttons) are rebuilt in the new language.
            _renderedTabLabels = null;
            UpdateTitle();
            UpdateCaretInfo();
            UpdateWordWrapState();
            UpdateSpellCheckState();
            UpdateEditorBgState();
            UpdateSyntaxStateTexts();
            UpdateMarkdownViewState();
            UpdateFormatText();
            ToolTipService.SetToolTip(FormatButton, S("format.title"));
            // The recent menu's "Clear list" item and a visible search counter are built on
            // the fly: rebuild them so neither keeps the previous language.
            UpdateRecentFilesMenu();
            if (SearchBar.Visibility == Visibility.Visible)
            {
                UpdateSearchCount();
            }
            // The bar's sentence and buttons are rebuilt when shown; a visible one would
            // otherwise keep the old language until the next tick.
            if (ExternalChangeBar.Visibility == Visibility.Visible)
            {
                ShowExternalChange(_externalChangeDecision);
            }
            else
            {
                ExternalReloadButton.Content = S("dialog.external.reload");
                ExternalCompareButton.Content = S("dialog.external.compare");
                ExternalDismissButton.Content = S("dialog.external.keep");
            }
            // Rebuild the palette results (and its status sentence) in the new language.
            if (IsCommandPaletteOpen)
            {
                RefreshCommandPalette();
            }
            RefreshSyntaxHighlighting();
        }

        #endregion

        #region Editor and Word Wrap

        private void ApplySavedWordWrap()
        {
            try
            {
                var wrap = ApplicationData.Current.LocalSettings.Values["WordWrap"];
                if (wrap is bool isWrap)
                {
                    WordWrapToggle.IsOn = isWrap;
                    Editor.TextWrapping = isWrap ? TextWrapping.Wrap : TextWrapping.NoWrap;
                    UpdateWordWrapState();
                }
            }
            catch (Exception ex)
            {
                Debug.Write($"Error loading word wrap setting: {ex.Message}");
            }
        }

        private void WordWrapToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized) return;
            Editor.TextWrapping = WordWrapToggle.IsOn ? TextWrapping.Wrap : TextWrapping.NoWrap;
            try { ApplicationData.Current.LocalSettings.Values["WordWrap"] = WordWrapToggle.IsOn; }
            catch (Exception ex) { Debug.Write($"Error saving word wrap setting: {ex.Message}"); }
            UpdateWordWrapState();
            RefreshSyntaxHighlighting();
        }

        // Keeps the toggle state label in sync (fixed-width label so the toggle never shifts).
        private void UpdateWordWrapState()
        {
            bool isOn = WordWrapToggle != null && WordWrapToggle.IsOn;
            WordWrapStateText.Text = isOn ? S("common.on") : S("common.off");
        }

        // Spell check stays off until the user asks for it (see SettingsDefaults.SpellCheck):
        // the TextBox then underlines misspelled words on its own, with the system spell checker.
        private void ApplySavedSpellCheck()
        {
            bool enabled = SettingsDefaults.SpellCheck;
            try
            {
                var v = ApplicationData.Current.LocalSettings.Values["SpellCheck"];
                if (v is bool on) enabled = on;
            }
            catch (Exception ex)
            {
                Debug.Write($"Error loading spell check setting: {ex.Message}");
            }

            SpellCheckToggle.IsOn = enabled;
            Editor.IsSpellCheckEnabled = enabled;
            // The alternative suggestions and the add-to-dictionary entry follow the toggle;
            // the autocorrect menu stays off so the editor never rewrites what was typed.
            Editor.IsTextPredictionEnabled = false;
            UpdateSpellCheckState();
        }

        private void SpellCheckToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized) return;
            Editor.IsSpellCheckEnabled = SpellCheckToggle.IsOn;
            try { ApplicationData.Current.LocalSettings.Values["SpellCheck"] = SpellCheckToggle.IsOn; }
            catch (Exception ex) { Debug.Write($"Error saving spell check setting: {ex.Message}"); }
            UpdateSpellCheckState();
        }

        // Keeps the spell check state label in sync (same fixed width as word wrap).
        private void UpdateSpellCheckState()
        {
            bool isOn = SpellCheckToggle != null && SpellCheckToggle.IsOn;
            SpellCheckStateText.Text = isOn ? S("common.on") : S("common.off");
        }


        // Transparent mode lets the window backdrop show through the text area.
        // On first run (no settings file yet) the default is the opaque editor
        // background, which is what the XAML theme dictionaries already provide.
        private void ApplySavedEditorBg()
        {
            bool transparent = SettingsDefaults.EditorTransparent;
            try
            {
                var v = ApplicationData.Current.LocalSettings.Values["EditorTransparent"];
                if (v is bool on) transparent = on;
            }
            catch (Exception ex)
            {
                Debug.Write($"Error loading editor background setting: {ex.Message}");
            }

            EditorBgToggle.IsOn = transparent;
            ApplyEditorBg(transparent, save: false);
        }

        private void EditorBgToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized) return;
            ApplyEditorBg(EditorBgToggle.IsOn);
        }

        // Transparent mode overrides every TextBox background state on both resource lookup paths
        // (plain local entries and the Light/Dark theme dictionaries), so hover/focus can never
        // repaint the text area. Opaque mode sets the theme-matching brush explicitly instead of
        // relying on ClearValue + style resolution.
        private void ApplyEditorBg(bool transparent, bool save = true)
        {
            var bg = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            string[] keys =
            {
                "TextControlBackground",
                "TextControlBackgroundPointerOver",
                "TextControlBackgroundFocused",
                "TextControlBackgroundDisabled"
            };
            // While highlighting is on, the TextBox itself has no background: the colored
            // layer behind it paints the editor background, so its colors show through.
            bool editorTransparent = transparent || _syntaxLayerActive;
            if (editorTransparent)
            {
                Editor.Background = bg;
                foreach (var key in keys)
                {
                    Editor.Resources[key] = bg;
                    SetEditorThemeBrush("Light", key, bg);
                    SetEditorThemeBrush("Dark", key, bg);
                }
            }
            else
            {
                // Explicit opaque brush for the current theme (no ClearValue: the final
                // background must not depend on default style resolution).
                Editor.Background = GetOpaqueTextBrush();
                foreach (var key in keys)
                {
                    Editor.Resources.Remove(key);
                    RestoreEditorThemeBrush("Light", key);
                    RestoreEditorThemeBrush("Dark", key);
                }
            }
            // The plain editor foreground follows the theme explicitly: it must stay
            // readable after the highlighting layer hid it and then handed the text back.
            if (!_syntaxForegroundHidden)
            {
                Editor.Foreground = GetEditorTextBrush();
            }
            // The Markdown preview keeps following the user's background setting only.
            MarkdownPreviewHost.Background = transparent ? bg : GetOpaqueTextBrush();
            if (save)
            {
                try { ApplicationData.Current.LocalSettings.Values["EditorTransparent"] = transparent; }
                catch (Exception ex) { Debug.Write($"Error saving editor background setting: {ex.Message}"); }
            }
            // Force ThemeResource re-resolution so the overridden brushes apply immediately.
            // WinUI has no public API to invalidate theme-resource references on an element,
            // so flipping RequestedTheme and restoring it is the established workaround.
            var currentTheme = Editor.RequestedTheme;
            Editor.RequestedTheme = currentTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
            Editor.RequestedTheme = currentTheme;
            UpdateEditorBgState();
            if (_syntaxLayerActive)
            {
                _syntaxBackdropKey = string.Empty;
                UpdateSyntaxBackdrop();
            }
        }

        // Opaque editor background colors. MUST stay in sync with the Editor TextBox
        // ThemeDictionaries in MainWindow.xaml (Light #FFFFFF / Dark #202020): WinUI
        // XAML cannot reference these constants, so both sides carry the values.
        private static readonly Windows.UI.Color OpaqueLightColor = Windows.UI.Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
        private static readonly Windows.UI.Color OpaqueDarkColor = Windows.UI.Color.FromArgb(0xFF, 0x20, 0x20, 0x20);

        // Opaque brush shared by the editor and the Markdown preview host.
        // Must match the XAML ThemeDictionaries in Editor.Resources (#FFFFFF light / #202020 dark).
        private Microsoft.UI.Xaml.Media.Brush GetOpaqueTextBrush()
        {
            return new SolidColorBrush(GetOpaqueEditorColor());
        }

        // Foreground of the plain editor (highlighting off): white on the dark editor,
        // black on the light one.
        private Brush GetEditorTextBrush()
        {
            return new SolidColorBrush(IsEditorDark() ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black);
        }

        // The opaque editor background color for the current theme.
        private Windows.UI.Color GetOpaqueEditorColor()
        {
            bool isDark = false;
            try
            {
                if (this.Content is FrameworkElement root)
                {
                    if (root.RequestedTheme == ElementTheme.Dark) isDark = true;
                    else if (root.RequestedTheme == ElementTheme.Light) isDark = false;
                    else isDark = root.ActualTheme == ElementTheme.Dark;
                }
                else
                {
                    isDark = Editor.ActualTheme == ElementTheme.Dark;
                }
            }
            catch (Exception ex)
            {
                Debug.Write($"Error resolving editor theme: {ex.Message}");
            }
            return isDark ? OpaqueDarkColor : OpaqueLightColor;
        }

        // Saves the XAML-defined theme brush once, then overrides it.
        private void SetEditorThemeBrush(string theme, string key, Microsoft.UI.Xaml.Media.Brush brush)
        {
            try
            {
                if (Editor.Resources.ThemeDictionaries.TryGetValue(theme, out var entry) && entry is ResourceDictionary rd)
                {
                    string slot = theme + "/" + key;
                    if (!_origEditorBgBrushes.ContainsKey(slot))
                        _origEditorBgBrushes[slot] = rd.TryGetValue(key, out var current) ? current as Microsoft.UI.Xaml.Media.Brush : null;
                    rd[key] = brush;
                }
            }
            catch (Exception ex)
            {
                Debug.Write($"Error overriding editor theme brush: {ex.Message}");
            }
        }

        // Restores the XAML-defined theme brush; leaves it alone if we never overrode it.
        private void RestoreEditorThemeBrush(string theme, string key)
        {
            try
            {
                if (!_origEditorBgBrushes.TryGetValue(theme + "/" + key, out var orig)) return;
                if (Editor.Resources.ThemeDictionaries.TryGetValue(theme, out var entry) && entry is ResourceDictionary rd)
                {
                    if (orig != null) rd[key] = orig;
                    else rd.Remove(key);
                }
            }
            catch (Exception ex)
            {
                Debug.Write($"Error restoring editor theme brush: {ex.Message}");
            }
        }

        // Keeps the toggle state label in sync (fixed-width label so the toggle never shifts).
        private void UpdateEditorBgState()
        {
            bool isOn = EditorBgToggle != null && EditorBgToggle.IsOn;
            EditorBgStateText.Text = isOn ? S("common.on") : S("common.off");
        }

        #region Font Zoom

        // Editor font size zoom bounds; the default matches the XAML FontSize of the TextBox.
        private const double EditorFontSizeDefault = 14;
        private const double EditorFontSizeMin = 10;
        private const double EditorFontSizeMax = 48;

        private void ApplySavedEditorFontSize()
        {
            try
            {
                if (ApplicationData.Current.LocalSettings.Values["EditorFontSize"] is double size)
                {
                    Editor.FontSize = Math.Clamp(size, EditorFontSizeMin, EditorFontSizeMax);
                }
            }
            catch (Exception ex)
            {
                Debug.Write($"Error loading editor font size: {ex.Message}");
            }
        }

        // Debounced persist of the editor font size. Ctrl+wheel fires many ticks per
        // gesture; the LocalSettings write is coalesced so each notch does not hit the
        // settings store. One save lands ~500 ms after the last zoom.
        private Microsoft.UI.Dispatching.DispatcherQueueTimer? _fontSizeSaveTimer;

        private void QueueFontSizeSave()
        {
            if (_fontSizeSaveTimer is null)
            {
                _fontSizeSaveTimer = DispatcherQueue.CreateTimer();
                _fontSizeSaveTimer.Interval = TimeSpan.FromMilliseconds(500);
                _fontSizeSaveTimer.Tick += (s, e) =>
                {
                    _fontSizeSaveTimer.Stop();
                    try { ApplicationData.Current.LocalSettings.Values["EditorFontSize"] = Editor.FontSize; }
                    catch (Exception ex) { Debug.Write($"Error saving editor font size: {ex.Message}"); }
                };
            }
            _fontSizeSaveTimer.Stop();
            _fontSizeSaveTimer.Start();
        }

        // Zooms the editor text and persists it. The Markdown preview keeps its fixed
        // sizes on purpose: this is an editor-only feature.
        private void ZoomEditorFont(double newSize)
        {
            Editor.FontSize = Math.Clamp(newSize, EditorFontSizeMin, EditorFontSizeMax);
            QueueFontSizeSave();
        }

        private void ZoomIn_Click(object sender, RoutedEventArgs e)
        {
            ZoomEditorFont(Editor.FontSize + 1);
        }

        private void ZoomOut_Click(object sender, RoutedEventArgs e)
        {
            ZoomEditorFont(Editor.FontSize - 1);
        }

        private void ZoomReset_Click(object sender, RoutedEventArgs e)
        {
            ZoomEditorFont(EditorFontSizeDefault);
        }

        #endregion

        #endregion

        private void UpdateTitle()
        {
            var untitled = S("doc.untitled");
            var ready = S("status.ready");
            var name = _currentFile != null ? _currentFile.Name : untitled;
            var dirtyMark = _isDirty ? "*" : "";
            this.Title = $"Skrib - {name}{dirtyMark}";
            if (WindowTitleText != null)
            {
                WindowTitleText.Text = "Skrib";
            }
            if (WindowTitleStatus != null)
            {
                // Show the dirty marker in the visible custom title bar, not only in the OS title.
                WindowTitleStatus.Text = $"{name}{dirtyMark}";
            }
            if (DirtyIndicator != null)
            {
                // Same state as the * in the tab and the title bar, shown in the status bar.
                DirtyIndicator.Visibility = _isDirty ? Visibility.Visible : Visibility.Collapsed;
            }
            try
            {
                StatusText.Text = _currentFile != null ? _currentFile.Path : ready;
            }
            catch (Exception ex)
            {
                Debug.Write($"Error reading file path: {ex.Message}");
                StatusText.Text = _currentFile != null ? _currentFile.Name : ready;
            }
            UpdateMarkdownViewState();
            UpdateTabBar();
        }

        // Text last loaded programmatically, used to recognise a delayed TextChanged as
        // part of the load rather than as a user edit (see Editor_TextChanged).
        private string? _loadedText;

        // Sets editor text without flagging the document as dirty.
        private void SetEditorText(string text)
        {
            _suppressDirty = true;
            try
            {
                Editor.Text = text;
            }
            finally
            {
                // What the TextBox actually holds, not the file text: it normalises line
                // breaks ("\r\n" becomes "\r"), so comparing against the raw text would
                // always look like an edit.
                _loadedText = Editor.Text;
                _suppressDirty = false;
            }
            _isDirty = false;
            if (_showMarkdownPreview)
            {
                if (IsMarkdownFile()) RenderMarkdownPreview();
                else SetMarkdownPreview(false);
            }
            UpdateTitle();
            UpdateCaretInfo();
            RefreshSyntaxHighlighting();
        }

        // The document is modified when its text or its save format differs from what was last
        // loaded from disk or saved: undoing an edit back to that state clears the mark.
        private bool TextDiffersFromDisk => !string.Equals(Editor.Text, _diskText, StringComparison.Ordinal);

        private bool FormatDiffersFromDisk =>
            _currentFileEncoding != _diskEncoding || _currentFileLineEnding != _diskLineEnding;

        private void RefreshDirtyState()
        {
            bool wasDirty = _isDirty;
            _isDirty = TextDiffersFromDisk || FormatDiffersFromDisk;
            // Undoing back to the saved text leaves nothing to recover: drop the draft that
            // was written while the document was modified, or the next launch would offer it.
            if (wasDirty && !_isDirty) ClearDraftIfOwned();
        }

        // Takes the current text and format as the on-disk version: called after a load, a save
        // or a reload, never for a restored backup or draft (those are not on disk).
        private void MarkClean()
        {
            _diskText = Editor.Text;
            _diskEncoding = _currentFileEncoding;
            _diskLineEnding = _currentFileLineEnding;
            _isDirty = false;
        }

        // Takes the snapshot that was just written as the on-disk version. If the editor
        // changed while the write was in flight, those edits are not on disk: the document
        // stays modified and the draft keeps them.
        private void MarkSavedSnapshot(string text, TextFileEncoding encoding, LineEnding lineEnding)
        {
            _diskText = text;
            _diskEncoding = encoding;
            _diskLineEnding = lineEnding;
            RefreshDirtyState();
            if (_isDirty) SaveDraft();
            else ClearDraft();
            UpdateTitle();
        }

        // One coalesced dispatcher callback for the title / status-bar refresh. The caret
        // info scans the text from the start, and SelectionChanged fires per keystroke and
        // per drag-select movement, so batching keeps large documents responsive.
        private void QueueUiRefresh()
        {
            if (_uiRefreshQueued)
            {
                return;
            }
            _uiRefreshQueued = true;
            if (!DispatcherQueue.TryEnqueue(() =>
            {
                _uiRefreshQueued = false;
                UpdateTitle();
                UpdateCaretInfo();
            }))
            {
                // The dispatcher refused the callback (shutting down): unblock so a
                // later queue can still refresh the title and caret info.
                _uiRefreshQueued = false;
            }
        }

        private void Editor_TextChanged(object sender, TextChangedEventArgs e)
        {
            // Invalidate before the dirty check: SetEditorText suppresses the dirty flag
            // but still replaces the text, and the line-start and match caches must follow.
            _lineStartsValid = false;
            _cachedMatches = null;
            RefreshSyntaxHighlighting();
            if (_suppressDirty)
            {
                return;
            }
            // WinUI raises a second TextChanged a few milliseconds after the text is set
            // programmatically (seen when a document is replaced while one is displayed).
            // It carries the very text we just loaded, so it is not a user edit: without
            // this, opening a file left the document "modified" and the next open asked
            // to save it.
            if (_loadedText is not null && string.Equals(Editor.Text, _loadedText, StringComparison.Ordinal))
            {
                _loadedText = null;
                return;
            }
            _loadedText = null;
            RefreshDirtyState();
            QueueUiRefresh();
            if (SearchBar.Visibility == Visibility.Visible)
            {
                _cachedMatches = null;
                UpdateSearchCount();
            }
            UpdateFormatText();
        }

        private void Editor_SelectionChanged(object sender, RoutedEventArgs e)
        {
            UpdateSyntaxSelectionHighlight();
            QueueUiRefresh();
        }

        // Cached line-start offsets for the caret info. SelectionChanged fires on every
        // selection move, so the line/col lookup is a binary search over starts rebuilt
        // only when the text actually changed (Editor_TextChanged invalidates).
        private readonly List<int> _lineStarts = new() { 0 };
        private bool _lineStartsValid;

        // Updates the line/column/character count shown in the status bar.
        private void UpdateCaretInfo()
        {
            string text = Editor?.Text ?? string.Empty;
            int pos = Editor != null ? Editor.SelectionStart : 0;
            pos = Math.Max(0, Math.Min(pos, text.Length));

            if (!_lineStartsValid)
            {
                _lineStarts.Clear();
                // The TextBox normalises line breaks to CR, while a file read from disk can
                // still hold CRLF or LF: the shared helper accepts all three.
                _lineStarts.AddRange(LineNavigation.GetLineStarts(text));
                _lineStartsValid = true;
            }

            // Binary search: greatest line start <= caret position.
            int lo = 0;
            int hi = _lineStarts.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (_lineStarts[mid] <= pos) lo = mid;
                else hi = mid - 1;
            }
            int line = lo + 1;
            int col = pos - _lineStarts[lo] + 1;
            string countLabel = S("status.chars");
            if (_showMarkdownPreview)
                CaretInfoText.Text = S("status.preview") + text.Length + " " + countLabel;
            else
                CaretInfoText.Text = $"{string.Format(S("status.lnCol"), line, col)} | {text.Length} {countLabel}";
        }

        #region Encoding and Line Endings

        // Shows the encoding and line-ending conventions of the open file, which are applied
        // again at every save (see TextFileCodec): without them the user cannot tell what the
        // next save will write.
        private void UpdateFormatText()
        {
            if (FormatText == null) return;
            FormatText.Text = TextFileCodec.Describe(_currentFileEncoding)
                + " \u00B7 " + TextFileCodec.Describe(_currentFileLineEnding);
        }

        private void FormatButton_Click(object sender, RoutedEventArgs e)
        {
            ShowFormatMenuAsync();
        }

        // Converts the document to the chosen encoding and line endings. Nothing is written
        // here: the choice is applied by the next save (Format save), which also keeps the
        // current version as the .bak, so a conversion is never one-way.
        private void ShowFormatMenuAsync()
        {
            try
            {
                if (this.Content?.XamlRoot == null) return;
                var flyout = new MenuFlyout();

                foreach (var encoding in new[]
                {
                    TextFileEncoding.Utf8NoBom, TextFileEncoding.Utf8Bom, TextFileEncoding.Utf16Le,
                    TextFileEncoding.Utf16Be, TextFileEncoding.Utf32Le, TextFileEncoding.Utf32Be,
                    TextFileEncoding.Ansi
                })
                {
                    var item = new ToggleMenuFlyoutItem
                    {
                        Text = encoding == TextFileEncoding.Ansi ? S("format.system") : TextFileCodec.Describe(encoding),
                        IsChecked = encoding == _currentFileEncoding,
                        Tag = encoding,
                    };
                    item.Click += FormatEncoding_Click;
                    flyout.Items.Add(item);
                }

                flyout.Items.Add(new MenuFlyoutSeparator());

                foreach (var lineEnding in new[] { LineEnding.CrLf, LineEnding.Lf, LineEnding.Cr })
                {
                    var item = new ToggleMenuFlyoutItem
                    {
                        Text = TextFileCodec.Describe(lineEnding),
                        IsChecked = lineEnding == _currentFileLineEnding,
                        Tag = lineEnding,
                    };
                    item.Click += FormatLineEnding_Click;
                    flyout.Items.Add(item);
                }

                flyout.Items.Add(new MenuFlyoutSeparator());
                // Explains the menu: the choices above only take effect on save.
                flyout.Items.Add(new MenuFlyoutItem { Text = S("format.hint"), IsEnabled = false });
                var saveAs = new MenuFlyoutItem { Text = S("format.convert") };
                saveAs.Click += (_, _) => { _ = SaveConvertedAsync(); };
                flyout.Items.Add(saveAs);

                flyout.ShowAt(FormatButton);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error showing the format menu: {ex.Message}");
            }
        }

        private void FormatEncoding_Click(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleMenuFlyoutItem item && item.Tag is TextFileEncoding encoding)
            {
                _currentFileEncoding = encoding;
                // The document now saves differently from what is on disk.
                RefreshDirtyState();
                UpdateFormatText();
                UpdateTitle();
            }
        }

        private void FormatLineEnding_Click(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleMenuFlyoutItem item && item.Tag is LineEnding lineEnding)
            {
                _currentFileLineEnding = lineEnding;
                RefreshDirtyState();
                UpdateFormatText();
                UpdateTitle();
            }
        }

        // Saves the document with the chosen encoding and line endings. The original file is
        // replaced (SaveAsync writes through SafeFileWriter, which keeps the previous version
        // as .bak); only Save As may open a picker, and only for an untitled document.
        private async Task SaveConvertedAsync()
        {
            try
            {
                if (_currentFile != null) await SaveAsync();
                else await SaveAsAsync();
            }
            catch (Exception ex)
            {
                await ShowErrorAsync(S("error.save"), ex.Message);
            }
        }

        #endregion

        private async void OpenFile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var picker = new FileOpenPicker();
                try { InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this)); }
catch (Exception ex) { Debug.Write($"Error initializing file picker: {ex.Message}"); }
                picker.FileTypeFilter.Clear();
                foreach (var extension in CommandLineHelper.SupportedExtensions)
                {
                    picker.FileTypeFilter.Add(extension);
                }

                var file = await picker.PickSingleFileAsync();
                // The save prompt and the size guard live in the shared open path:
                // prompting here too would run twice after "Don't save" (the
                // document stays dirty).
                if (file != null) await OpenFileFromStorageFileAsync(file);
            }
            catch (Exception ex)
            {
                await ShowErrorAsync(S("error.open"), ex.Message);
            }
        }

        private async void SaveFile_Click(object sender, RoutedEventArgs e)
        {
            try { await SaveAsync(); } catch (Exception ex) { await ShowErrorAsync(S("error.save"), ex.Message); }
        }

        private async void SaveAsFile_Click(object sender, RoutedEventArgs e)
        {
            try { await SaveAsAsync(); } catch (Exception ex) { await ShowErrorAsync(S("error.save"), ex.Message); }
        }

        // Puts the previous version back in the editor: the backup of the current document is
        // read, decoded and shown, and the document is marked modified so the restore only
        // reaches the disk through an explicit save (which keeps the discarded version as the
        // new .bak). Nothing is written here, so an accidental invocation costs nothing.
        private async void RestoreBackup_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string? path = _currentFile?.Path;
                if (!BackupFile.Exists(path))
                {
                    await ShowErrorAsync(S("error.restoreBackup"), S("error.noBackup"));
                    return;
                }
                // Read the backup before the save prompt: saving the current edits rotates
                // the .bak file (the replaced version becomes the backup), which would drop
                // the very version the user asked to restore.
                byte[] backupBytes = await Task.Run(() => File.ReadAllBytes(BackupFile.GetPath(path!)));
                // Restoring replaces what is on screen: unsaved work is saved or dropped
                // first, exactly like opening another document.
                if (!await AskSaveIfNeededAsync())
                {
                    return;
                }
                // Saving may have fallen back to Save As (file gone or locked): the backup
                // belongs to the original path and must not land in another document.
                if (!string.Equals(_currentFile?.Path, path, StringComparison.OrdinalIgnoreCase))
                {
                    await ShowErrorAsync(S("error.restoreBackup"), S("error.backupChanged"));
                    return;
                }

                await RestoreFromBackupAsync(path!, backupBytes);
            }
            catch (Exception ex)
            {
                await ShowErrorAsync(S("error.restoreBackup"), ex.Message);
            }
        }

        // Reads the backup of <paramref name="path"/> into the editor without touching the
        // disk. Shared by the command and the startup prompt.
        private async Task RestoreFromBackupAsync(string path, byte[]? backupBytes = null)
        {
            // The read runs off the UI thread for the same reason as the save; bytes read
            // before a save prompt are passed in so the rotated .bak cannot replace them.
            byte[] bytes = backupBytes
                ?? await Task.Run(() => File.ReadAllBytes(BackupFile.GetPath(path)));
            var (text, encoding) = TextFileCodec.Decode(bytes);
            // The backup carries its own encoding and line endings: reusing them keeps
            // the restored text byte-compatible with the version it came from.
            _currentFileEncoding = encoding;
            _currentFileLineEnding = TextFileCodec.DetectLineEnding(text);
            SetEditorText(text);
            // SetEditorText clears the flag: the restored text is not on disk yet, so the
            // document is modified until the user saves it.
            _isDirty = true;
            UpdateFormatText();
            UpdateTitle();
        }

        // HResult for E_ACCESSDENIED (0x80070005): the save target is locked or access denied.
        private const int FileAccessDenied = unchecked((int)0x80070005);

        private async Task<bool> SaveAsync()
        {
            var tab = _tabs.Active;
            if (tab is null) return false;
            if (_currentFile == null)
            {
                return await SaveAsAsync();
            }
            var file = _currentFile;
            // Capture what is written before the await: edits typed during the write are not
            // part of the saved bytes and must stay marked as unsaved.
            string text = Editor.Text;
            var encoding = _currentFileEncoding;
            var lineEnding = _currentFileLineEnding;
            // Keep the tab snapshot current in case the user switches tabs while the write runs.
            tab.Text = text;
            tab.Encoding = encoding;
            tab.LineEnding = lineEnding;
            tab.IsDirty = _isDirty;
            try
            {
                await WriteFileAsync(file, TextFileCodec.Encode(text, encoding, lineEnding));
            }
            catch (FileNotFoundException)
            {
                // The original file was moved or deleted: fall back to Save As.
                if (!ReferenceEquals(_tabs.Active, tab)) return true;
                return await SaveAsAsync();
            }
            catch (Exception ex) when (ex.HResult == FileAccessDenied)
            {
                // Access denied: fall back to Save As so the user can pick a new location.
                if (!ReferenceEquals(_tabs.Active, tab)) return true;
                return await SaveAsAsync();
            }
            // Another tab was shown while the write was in flight: its state must not be
            // touched by the save of this one; the saved version is recorded in the tab.
            if (!ReferenceEquals(_tabs.Active, tab))
            {
                MarkInactiveTabSaved(tab, file, text, encoding, lineEnding);
                return true;
            }
            if (!ReferenceEquals(_currentFile, file)) return true;
            // The file just written is the version the editor held when the save started:
            // re-arm the external change watch so the save itself is not reported as another
            // program's rewrite.
            WatchCurrentFile();
            MarkSavedSnapshot(text, encoding, lineEnding);
            return true;
        }

        // Takes the file just written as the on-disk version of a tab that is not shown: its
        // label and external-change watch follow, without touching the tab on screen.
        private void MarkInactiveTabSaved(DocumentTab tab, StorageFile file, string text,
            TextFileEncoding encoding, LineEnding lineEnding)
        {
            tab.File = file;
            tab.DiskText = text;
            tab.DiskEncoding = encoding;
            tab.DiskLineEnding = lineEnding;
            tab.IsDirty = !string.Equals(tab.Text, tab.DiskText, StringComparison.Ordinal)
                || tab.Encoding != tab.DiskEncoding || tab.LineEnding != tab.DiskLineEnding;
            // The file now on disk is this tab's own write, not an external change.
            tab.KnownWriteTimeUtc = ExternalChange.WriteTimeUtc(file.Path);
            tab.ExternalDismissed = false;
            tab.ExternalDismissedAt = null;
            UpdateTabBar();
        }

        private async Task<bool> SaveAsAsync()
        {
            var picker = new FileSavePicker();
            try { InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this)); }
catch (Exception ex) { Debug.Write($"Error initializing file picker: {ex.Message}"); }
            picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            // Keep the current file's extension as the default choice: a .md document
            // saved with the plain defaults would silently become name.txt.
            string currentExtension = _currentFile != null ? Path.GetExtension(_currentFile.Name).ToLowerInvariant() : string.Empty;
            bool isMd = _currentFile != null && IsMarkdownFile();
            string defaultExtension = CommandLineHelper.IsSupportedExtension(currentExtension)
                ? currentExtension
                : ".txt";
            picker.DefaultFileExtension = defaultExtension;
            var untitled = S("doc.untitled");
            var txtLabel = S("saveAs.txtType");
            var mdLabel = S("saveAs.mdType");
            picker.SuggestedFileName = _currentFile != null ? Path.GetFileNameWithoutExtension(_currentFile.Name) : untitled;
            picker.FileTypeChoices.Clear();
            // Every supported extension must live in exactly one choice.
            bool defaultIsGrouped = defaultExtension == ".txt" || CommandLineHelper.IsMarkdownExtension(defaultExtension);
            if (!defaultIsGrouped)
            {
                // The current file's own type comes first so the picker keeps it.
                picker.FileTypeChoices.Add(ExtensionLabel(defaultExtension), new List<string> { defaultExtension });
            }
            var txtChoice = new List<string> { ".txt" };
            var mdChoice = new List<string>(CommandLineHelper.MarkdownExtensions);
            if (isMd)
            {
                picker.FileTypeChoices.Add(mdLabel, mdChoice);
                picker.FileTypeChoices.Add(txtLabel, txtChoice);
            }
            else
            {
                picker.FileTypeChoices.Add(txtLabel, txtChoice);
                picker.FileTypeChoices.Add(mdLabel, mdChoice);
            }
            // Every other supported text format, grouped in one choice.
            var otherExtensions = new List<string>();
            foreach (var extension in CommandLineHelper.SupportedExtensions)
            {
                if (extension == ".txt" || CommandLineHelper.IsMarkdownExtension(extension)) continue;
                if (string.Equals(extension, defaultExtension, StringComparison.OrdinalIgnoreCase)) continue;
                otherExtensions.Add(extension);
            }
            if (otherExtensions.Count > 0)
            {
                picker.FileTypeChoices.Add(S("saveAs.otherTextType"), otherExtensions);
            }
            var file = await picker.PickSaveFileAsync();
            if (file == null) return false;
            var tab = _tabs.Active;
            if (tab is null) return false;
            // Capture what is written before the await: edits typed during the write are not
            // part of the saved bytes and must stay marked as unsaved.
            string text = Editor.Text;
            var encoding = _currentFileEncoding;
            var lineEnding = _currentFileLineEnding;
            tab.Text = text;
            tab.Encoding = encoding;
            tab.LineEnding = lineEnding;
            tab.IsDirty = _isDirty;
            await WriteFileAsync(file, TextFileCodec.Encode(text, encoding, lineEnding));
            AddToRecentFiles(file);
            if (!ReferenceEquals(_tabs.Active, tab))
            {
                // The tab was left while the write ran: record the saved file in its snapshot.
                MarkInactiveTabSaved(tab, file, text, encoding, lineEnding);
                return true;
            }
            _currentFile = file;
            RefreshSyntaxHighlighting();
            RememberSession(FindRecentToken(file.Path), file.Path);
            // A save is not an external change: re-subscribe without reporting it.
            WatchCurrentFile();
            MarkSavedSnapshot(text, encoding, lineEnding);
            return true;
        }

        // Saves through SafeFileWriter: the bytes land in a temporary file, reach the disk,
        // then replace the document in one rename, with the previous version kept in .bak.
        // A WinRT storage file without a real path keeps the direct write.
        private static async Task WriteFileAsync(StorageFile file, byte[] bytes)
        {
            string path = file.Path;
            if (string.IsNullOrEmpty(path))
            {
                await FileIO.WriteBytesAsync(file, bytes);
                return;
            }
            // The flush and the rename block the thread: keep them off the UI thread.
            await Task.Run(() => SafeFileWriter.Write(path, bytes));
        }

        // The startup prompts run right after the window is activated, before its content is
        // loaded: a ContentDialog needs the XamlRoot, which only exists once the content is in
        // the visual tree. Wait for it instead of dropping the prompt.
        private async Task<bool> WaitForXamlRootAsync()
        {
            if (this.Content?.XamlRoot != null) return true;
            if (this.Content is not FrameworkElement root) return false;

            var loaded = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnLoaded(object sender, RoutedEventArgs e) => loaded.TrySetResult(true);
            root.Loaded += OnLoaded;
            try
            {
                // The content can finish loading between the check above and the subscription.
                if (root.XamlRoot != null) loaded.TrySetResult(true);
                await loaded.Task;
            }
            finally
            {
                root.Loaded -= OnLoaded;
            }
            return this.Content?.XamlRoot != null;
        }

        // Startup prompt, run after a launch opened a document: when that document's backup
        // was written after it, the backup holds work the document never received (the save
        // was interrupted, or the document was replaced from elsewhere). Returns untouched
        // when the backup is not newer, which is the case after every ordinary save. The
        // backup is only read into the editor, like the Restore backup command: nothing
        // reaches the disk until the user saves.
        public async Task OfferBackupRestoreAsync()
        {
            try
            {
                string? path = _currentFile?.Path;
                if (!BackupFile.IsNewerThanDocument(path))
                {
                    return;
                }
                if (!await WaitForXamlRootAsync()) return;
                var culture = System.Globalization.CultureInfo.CurrentCulture;
                var backupPath = BackupFile.GetPath(path!);
                var dialog = new ContentDialog
                {
                    Title = S("dialog.backupNewer.title"),
                    Content = string.Format(S("dialog.backupNewer.body"),
                        BackupFile.Describe(path, File.GetLastWriteTime(backupPath), culture)),
                    PrimaryButtonText = S("dialog.backupNewer.restore"),
                    CloseButtonText = S("dialog.backupNewer.keep"),
                    DefaultButton = ContentDialogButton.Close,
                    // A ContentDialog follows the application theme, not the window's.
                    RequestedTheme = LoadTheme(),
                    XamlRoot = this.Content.XamlRoot
                };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                {
                    return;
                }

                // Keep the newer backup in memory before any save: saving rotates .bak and
                // would drop the very version the user chose to restore.
                byte[] backupBytes = await Task.Run(() => File.ReadAllBytes(backupPath));
                if (_isDirty && !await SaveAsync())
                {
                    return;
                }
                await RestoreFromBackupAsync(path!, backupBytes);
            }
            catch (Exception ex)
            {
                await ShowErrorAsync(S("error.restoreBackup"), ex.Message);
            }
        }

        #region Draft

        // Keeps a draft of the edited text. The timer runs on the UI thread, so the editor
        // text is read and written without touching another thread's XAML state, and it ticks
        // on idle time rather than on input: typing never reaches the disk.
        private void StartDraftTimer()
        {
            _draftTimer = DispatcherQueue.CreateTimer();
            _draftTimer.Interval = TimeSpan.FromSeconds(DraftIntervalSeconds);
            _draftTimer.Tick += (_, _) => SaveDraft();
            _draftTimer.Start();
        }

        // Keeps a draft of the edited text. The timer runs on the UI thread, so the editor
        // text is read and written without touching another thread's XAML state.
        // Startup prompt shared by every launch shape (.txt/.md association, command line, plain
        // launch): the newer-backup offer only makes sense for a document opened by the launch,
        // the draft offer for the unsaved work that launch does not hold.
        public async Task OfferStartupRecoveryAsync()
        {
            await OfferBackupRestoreAsync();
            await OfferDraftRestoreAsync();
        }

        // Writes the draft of any modified document, with the file it belongs to. A saved
        // document's .bak only holds the last saved version, so the edits made since then are
        // nowhere else until the next save. An empty document has nothing to recover.
        // Called only on idle boundaries — the timer tick and the startup prompt — never from
        // the typing path (Editor_TextChanged): a disk write must not run per keystroke.
        private void SaveDraft()
        {
            try
            {
                if (!DraftFile.ShouldWrite(Editor.Text, _isDirty)) return;
                DraftFile.Write(_draftFolder, Editor.Text, _currentFile?.Path);
            }
            catch (Exception ex)
            {
                // Losing the draft is not a reason to interrupt the user's writing.
                Debug.Write($"Error writing the draft: {ex.Message}");
            }
        }

        private void ClearDraft()
        {
            try { DraftFile.Delete(_draftFolder); }
            catch (Exception ex) { Debug.Write($"Error deleting the draft: {ex.Message}"); }
        }

        // Deletes the draft only when it belongs to the document in the editor: the draft
        // file is shared, so clearing it blindly would drop another file's unsaved work.
        private void ClearDraftIfOwned()
        {
            if (DraftFile.BelongsTo(_draftFolder, _currentFile?.Path)) ClearDraft();
        }

        // Offers the draft of the document the editor holds, named or untitled. The timer
        // ticks at most DraftIntervalSeconds ago, so the text lost to a crash is at most that
        // fresh. A draft of another file is left for the launch that reopens it, and the
        // restored text only enters the editor: nothing is written until the user saves.
        public async Task OfferDraftRestoreAsync()
        {
            try
            {
                _draftTimer?.Stop();
                var draft = DraftFile.Read(_draftFolder);
                _draftTimer?.Start();
                string? documentPath = _currentFile?.Path;
                var offer = DraftFile.DecideOffer(draft, Editor.Text, documentPath);
                if (offer == DraftFile.Offer.None)
                {
                    // Nothing to recover here. A draft of another file is kept for when that
                    // file is opened; a draft that holds nothing, or that this document already
                    // saved, is stale and would only prompt for nothing. A draft just restored
                    // into a modified document is the live copy: it stays until the next save.
                    bool holdsWork = draft is not null && DraftFile.ShouldKeep(draft.Text);
                    bool savedAlready = holdsWork
                        && DraftFile.IsSameDocument(draft!.DocumentPath, documentPath)
                        && !_isDirty;
                    if (!holdsWork || savedAlready) ClearDraft();
                    return;
                }
                if (!await WaitForXamlRootAsync()) return;

                var dialog = new ContentDialog
                {
                    Title = S("dialog.draft.title"),
                    Content = string.Format(
                        S(offer == DraftFile.Offer.Document ? "dialog.draft.bodyFile" : "dialog.draft.body"),
                        offer == DraftFile.Offer.Document
                            ? Path.GetFileName(draft!.DocumentPath)
                            : S("doc.unsavedDocument")),
                    PrimaryButtonText = S("dialog.draft.open"),
                    CloseButtonText = S("dialog.draft.discard"),
                    DefaultButton = ContentDialogButton.Primary,
                    RequestedTheme = LoadTheme(),
                    XamlRoot = this.Content.XamlRoot
                };
                bool restore = await dialog.ShowAsync() == ContentDialogResult.Primary;
                if (!restore)
                {
                    // Discarded on purpose: the draft must not be offered again.
                    ClearDraft();
                    return;
                }

                SetEditorText(draft!.Text);
                // Like a restored backup, the draft is not on disk: it stays modified until
                // the user saves it.
                _isDirty = true;
                UpdateTitle();
            }
            catch (Exception ex)
            {
                Debug.Write($"Error offering the draft: {ex.Message}");
            }
        }

        #endregion

        #region External changes

        // The file is polled instead of watched: one timestamp comparison every couple of
        // seconds is enough for a note, and it needs no handle on the folder, no buffer to
        // overflow and no cleanup when the document moves.
        private void StartExternalChangeTimer()
        {
            _externalChangeTimer = DispatcherQueue.CreateTimer();
            _externalChangeTimer.Interval = TimeSpan.FromSeconds(ExternalChangeCheckSeconds);
            _externalChangeTimer.Tick += (_, _) => CheckExternalChange();
            _externalChangeTimer.Start();
        }

        // Takes the open file as the version the editor holds: its timestamp becomes the
        // reference the periodic check compares against.
        private void WatchCurrentFile()
        {
            ExternalChangeBar.Visibility = Visibility.Collapsed;
            _externalChangeDismissedAt = null;
            _externalChangeDismissed = false;
            _knownWriteTimeUtc = ExternalChange.WriteTimeUtc(_currentFile?.Path);
        }

        // One tick: show the bar while the file on disk is newer than the version the editor
        // holds, or while it is gone or unreadable. Nothing counts as handled until the user
        // chooses — reloading, or dismissing, which takes the disk version as the reference.
        private void CheckExternalChange()
        {
            try
            {
                string? path = _currentFile?.Path;
                var decision = ExternalChange.DecideOnDisk(path, _knownWriteTimeUtc, _isDirty);
                if (decision == ExternalChange.Decision.Ignore) return;
                // The bar already reports a change: update it when the change becomes a
                // different one (a rewrite followed by a deletion, for example) instead of
                // leaving the old sentence and buttons on screen.
                if (ExternalChangeBar.Visibility == Visibility.Visible)
                {
                    if (decision != _externalChangeDecision) ShowExternalChange(decision);
                    return;
                }
                // A missing or unreadable file has no timestamp: the dismissal is remembered as
                // "nothing on disk", and any file that appears again is a new change.
                if (_externalChangeDismissed
                    && ExternalChange.WriteTimeUtc(path) == _externalChangeDismissedAt)
                {
                    return;
                }
                ShowExternalChange(decision);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error handling an external change: {ex.Message}");
            }
        }

        private void ShowExternalChange(ExternalChange.Decision decision)
        {
            _externalChangeDecision = decision;
            string name = Path.GetFileName(_currentFile?.Path ?? string.Empty);
            // A deleted file cannot be reloaded: the only safe ways out are saving elsewhere
            // or keeping the editor's version. Both stay one click away. An unreadable one can
            // still be retried once the other program lets go of it.
            ExternalChangeText.Text = decision switch
            {
                ExternalChange.Decision.WarnMissing => string.Format(S("dialog.external.missing"), name),
                ExternalChange.Decision.WarnUnreadable => string.Format(S("dialog.external.unreadable"), name),
                _ => string.Format(S("dialog.external.body"), name) + " " +
                    (decision == ExternalChange.Decision.Warn
                        ? S("dialog.external.loseChanges")
                        : S("dialog.external.reloadPrompt")),
            };
            ExternalReloadButton.Content = decision == ExternalChange.Decision.WarnMissing
                ? S("menu.saveAs")
                : S("dialog.external.reload");
            // Comparing only makes sense while a version is on disk to compare with.
            ExternalCompareButton.Content = S("dialog.external.compare");
            ExternalCompareButton.Visibility = decision is ExternalChange.Decision.OfferReload
                or ExternalChange.Decision.Warn
                ? Visibility.Visible
                : Visibility.Collapsed;
            ExternalDismissButton.Content = S("dialog.external.keep");
            ExternalChangeBar.Visibility = Visibility.Visible;
        }

        // Re-reads the file into the editor. The file's own encoding and line endings win, as
        // when it is opened; the document comes back unmodified, like a fresh open.
        private async void ExternalReload_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // The file was deleted or renamed: there is nothing to reload, so the same
                // button saves elsewhere instead of leaving the work without a home.
                if (_externalChangeDecision == ExternalChange.Decision.WarnMissing)
                {
                    await SaveAsAsync();
                    return;
                }

                ExternalChangeBar.Visibility = Visibility.Collapsed;
                string? path = _currentFile?.Path;
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

                byte[] bytes = await Task.Run(() => File.ReadAllBytes(path));
                var (text, encoding) = TextFileCodec.Decode(bytes);
                _currentFileEncoding = encoding;
                _currentFileLineEnding = TextFileCodec.DetectLineEnding(text);
                if (ExternalChange.IsSameText(text, Editor.Text))
                {
                    // Nothing actually changed: keep the undo history and the caret, but adopt
                    // the file's encoding and re-arm the watch so the bar does not come back.
                    MarkClean();
                    ClearDraftIfOwned();
                    UpdateFormatText();
                    WatchCurrentFile();
                    UpdateTitle();
                    return;
                }
                SetEditorText(text);
                MarkClean();
                ClearDraftIfOwned();
                UpdateFormatText();
                // The version just read is the one now on screen: changes from here on are new.
                WatchCurrentFile();
            }
            catch (Exception ex)
            {
                await ShowErrorAsync(S("error.readFile"), ex.Message);
            }
        }

        // Shows what reloading would change before the user chooses: the lines only the editor
        // holds would be lost, the lines only the file holds would arrive.
        private async void ExternalCompare_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string? path = _currentFile?.Path;
                if (string.IsNullOrEmpty(path) || this.Content?.XamlRoot == null) return;

                byte[] bytes = await Task.Run(() => File.ReadAllBytes(path));
                var (diskText, _) = TextFileCodec.Decode(bytes);
                var diff = LineDiff.Compare(Editor.Text, diskText);

                var panel = new StackPanel { Spacing = 2 };
                if (diff.IsEmpty)
                {
                    panel.Children.Add(DiffNote(S("dialog.diff.empty")));
                }
                else
                {
                    panel.Children.Add(DiffNote(string.Format(S("dialog.diff.summary"), diff.DiskOnly, diff.EditorOnly)));
                    panel.Children.Add(DiffNote(S("dialog.diff.legend")));
                    foreach (var row in diff.Rows) panel.Children.Add(DiffLine(row));
                    if (diff.Truncated)
                    {
                        panel.Children.Add(DiffNote(string.Format(S("dialog.diff.truncated"),
                            diff.ShownBlocks, diff.ChangedBlocks)));
                    }
                }

                var dialog = new ContentDialog
                {
                    Title = S("dialog.diff.title"),
                    Content = new ScrollViewer
                    {
                        Content = panel,
                        MaxHeight = 460,
                        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    },
                    CloseButtonText = S("dialog.diff.close"),
                    RequestedTheme = LoadTheme(),
                    XamlRoot = this.Content.XamlRoot,
                };
                await dialog.ShowAsync();
            }
            catch (Exception ex)
            {
                await ShowErrorAsync(S("error.readFile"), ex.Message);
            }
        }

        private static TextBlock DiffNote(string text)
        {
            return new TextBlock
            {
                Text = text,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 4),
            };
        }

        // One line of the comparison, monospace so the two columns of the document stay aligned.
        // The colours read on both the light and the dark dialog. A gap stands for the identical
        // stretch between two changed blocks.
        private TextBlock DiffLine(LineDiff.Row row)
        {
            if (row.Kind == LineDiff.Kind.Gap)
            {
                return new TextBlock
                {
                    Text = string.Format(S("dialog.diff.gap"), row.HiddenLines),
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 12,
                    Opacity = 0.7,
                    Margin = new Thickness(0, 2, 0, 2),
                };
            }

            string prefix = row.Kind switch
            {
                LineDiff.Kind.DiskOnly => "+ ",
                LineDiff.Kind.EditorOnly => "- ",
                _ => "  ",
            };
            var block = new TextBlock
            {
                Text = prefix + row.Text,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                TextWrapping = TextWrapping.NoWrap,
            };
            if (row.Kind == LineDiff.Kind.DiskOnly)
            {
                block.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(0xFF, 0x2E, 0x9E, 0x4F));
            }
            else if (row.Kind == LineDiff.Kind.EditorOnly)
            {
                block.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(0xFF, 0xD1, 0x34, 0x38));
            }
            return block;
        }

        // The editor's version stays: the next save replaces the other program's work, which is
        // the user's explicit choice here.
        private void ExternalDismiss_Click(object sender, RoutedEventArgs e)
        {
            ExternalChangeBar.Visibility = Visibility.Collapsed;
            // The editor wins for this version: no more prompts for it, and the next save is
            // not reported back as external. A later rewrite has a new timestamp and reports.
            // A file that is gone or unreadable has no timestamp to take over: the reference the
            // editor holds stays, and the dismissal itself (null) silences the bar.
            _externalChangeDismissed = true;
            _externalChangeDismissedAt = ExternalChange.WriteTimeUtc(_currentFile?.Path);
            if (_externalChangeDismissedAt is not null) _knownWriteTimeUtc = _externalChangeDismissedAt;
        }

        #endregion

        #region Session

        /// <summary>
        /// Reopens the document the previous session ended on. Called by a plain launch only:
        /// a file named on the command line, by the association or by a second instance wins.
        /// </summary>
        public async Task<bool> ResumeLastSessionAsync()
        {
            ResumeSession.Entry? entry = null;
            try
            {
                entry = ResumeSession.Parse(ApplicationData.Current.LocalSettings.Values["ResumeSession"] as string);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error loading the session: {ex.Message}");
            }
            if (entry is null) return false;

            try
            {
                var file = await StorageApplicationPermissions.FutureAccessList.GetFileAsync(entry.Token);
                // The shared open path runs the usual size guard and encoding detection; it
                // also records the file as the session (see RememberSession).
                await OpenFileFromStorageFileAsync(file);
                // The document is open: put the caret and the scroll back where they were,
                // and record that position again (opening it just overwrote the setting).
                ApplySessionPosition(entry);
                SaveSessionPosition();
                return true;
            }
            catch (Exception ex)
            {
                // Moved, deleted or no longer permitted: drop it and open an empty document.
                // The notice waits for the window to be shown, and a missing file is nothing
                // to report on every later launch.
                Debug.Write($"Error reopening the last session: {ex.Message}");
                ForgetSession();
                // Off the UI thread: touching the path from the window thread can block on a
                // disconnected network drive.
                string name = await Task.Run(() => Path.GetFileName(entry.Path));
                await ShowErrorAsync(S("resume.missing"),
                    string.Format(S("resume.missingBody"), name));
                return false;
            }
        }

        /// <summary>
        /// Records the document to reopen next launch with the caret and scroll the editor is at,
        /// or forgets it for an untitled one.
        /// </summary>
        private void RememberSession(string? fileToken, string? filePath)
        {
            try
            {
                ResumeSession.Entry? current = ResumeSession.Parse(
                    ApplicationData.Current.LocalSettings.Values["ResumeSession"] as string);
                var (line, column) = ResumeSession.LineColumnAt(Editor?.Text, Editor?.SelectionStart ?? 0);
                var next = ResumeSession.Next(current, fileToken, filePath, line, column,
                    _editorScrollViewer?.VerticalOffset ?? 0);
                if (ReferenceEquals(next, current))
                {
                    return;
                }
                if (next is null)
                {
                    ApplicationData.Current.LocalSettings.Values.Remove("ResumeSession");
                }
                else
                {
                    ApplicationData.Current.LocalSettings.Values["ResumeSession"] = ResumeSession.ToJson(next);
                }
            }
            catch (Exception ex)
            {
                Debug.Write($"Error remembering the session: {ex.Message}");
            }
        }

        private void ForgetSession()
        {
            try { ApplicationData.Current.LocalSettings.Values.Remove("ResumeSession"); }
            catch (Exception ex) { Debug.Write($"Error forgetting the session: {ex.Message}"); }
        }

        // The caret and the scroll belong to the session like the file itself: recorded when the
        // window closes, so the next launch reopens the document where the user left it. The
        // token comes from the stored entry when it names this file (a file can be missing from
        // the recent list) and from the recent list otherwise.
        private void SaveSessionPosition()
        {
            if (_currentFile is null)
            {
                // An untitled active tab is nothing to reopen: only the draft may survive.
                ForgetSession();
                return;
            }
            string path = _currentFile.Path;
            if (string.IsNullOrEmpty(path))
            {
                ForgetSession();
                return;
            }
            try
            {
                ResumeSession.Entry? current = ResumeSession.Parse(
                    ApplicationData.Current.LocalSettings.Values["ResumeSession"] as string);
                string? token = current is not null && string.Equals(current.Path, path, StringComparison.OrdinalIgnoreCase)
                    ? current.Token
                    : FindRecentToken(path);
                if (token is null) return;
                RememberSession(token, path);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error recording the session position: {ex.Message}");
            }
        }

        // Puts the caret where the previous session left it, and asks for its scroll offset.
        private void ApplySessionPosition(ResumeSession.Entry entry)
        {
            try
            {
                Editor.Select(ResumeSession.OffsetFor(Editor.Text, entry.Line, entry.Column), 0);
                if (entry.ScrollOffset <= 0) return;
                _pendingScrollOffset = entry.ScrollOffset;
                // The editor is laid out after the open: applying the offset now would be
                // overwritten by the layout that follows it.
                DispatcherQueue.TryEnqueue(ApplyPendingScroll);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error restoring the caret position: {ex.Message}");
            }
        }

        private void ApplyPendingScroll()
        {
            if (_editorScrollViewer is null) return;
            double offset = Math.Max(0, _pendingScrollOffset);
            _pendingScrollOffset = 0;
            try { _editorScrollViewer.ChangeView(null, offset, null, true); }
            catch (Exception ex) { Debug.Write($"Error restoring the scroll position: {ex.Message}"); }
        }

        #endregion

        private async Task<bool> AskSaveIfNeededAsync()
        {
            if (!_isDirty) return true;
            var dialog = new ContentDialog
            {
                Title = S("dialog.saveChanges.title"),
                Content = _currentFile != null
                    ? string.Format(S("dialog.saveChanges.bodyFile"), _currentFile.Name)
                    : S("dialog.saveChanges.body"),
                PrimaryButtonText = S("menu.save"),
                SecondaryButtonText = S("dialog.dontSave"),
                CloseButtonText = S("dialog.cancel"),
                // A ContentDialog follows the application theme, not the window's:
                // pin it to the saved theme or it shows dark in light mode.
                RequestedTheme = LoadTheme(),
                XamlRoot = this.Content.XamlRoot
            };
            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                return await SaveAsync();
            }
            else if (result == ContentDialogResult.Secondary)
            {
                // The edits were abandoned on purpose: the draft of this document must not
                // come back. A draft of the file about to be opened is left untouched.
                if (DraftFile.BelongsTo(_draftFolder, _currentFile?.Path)) ClearDraft();
                return true;
            }
            return false;
        }

        // Opens the project page on GitHub in the default browser.
        private async void GitHubButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await Launcher.LaunchUriAsync(new Uri("https://github.com/Gtisseran/Skrib"));
            }
            catch (Exception ex)
            {
                Debug.Write($"Error opening GitHub page: {ex.Message}");
            }
        }

        // Asks whether the report is a bug or an idea, then opens the matching prefilled
        // GitHub issue: label "bug" or "enhancement", plus the app and Windows versions.
        private async void IssueButton_Click(object sender, RoutedEventArgs e)
        {
            if (this.Content?.XamlRoot == null || _issueDialogOpen) return;
            _issueDialogOpen = true;
            try
            {
                IssueDialog.XamlRoot = this.Content.XamlRoot;
                // A ContentDialog follows the application theme, not the window's.
                IssueDialog.RequestedTheme = LoadTheme();
                IssueDialog.CloseButtonText = S("dialog.close");
                IssueDialogTitle.Text = S("about.issue.chooseTitle");
                IssueBugTitle.Text = S("about.issue.bug");
                IssueBugDesc.Text = S("about.issue.bug.desc");
                IssueIdeaTitle.Text = S("about.issue.idea");
                IssueIdeaDesc.Text = S("about.issue.idea.desc");
                double width = RootGrid.ActualWidth;
                if (!double.IsNaN(width) && width > 0)
                {
                    IssueDialogRoot.Width = Math.Clamp(width - 96, 240, 400);
                }
                await IssueDialog.ShowAsync();
            }
            catch (Exception ex)
            {
                Debug.Write($"Error showing the issue dialog: {ex.Message}");
            }
            finally
            {
                _issueDialogOpen = false;
            }
        }

        private async void IssueKind_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button button || button.Tag is not string tag) return;
            IssueDialog.Hide();
            try
            {
                var kind = tag == "idea" ? IssueLink.IssueKind.Idea : IssueLink.IssueKind.Bug;
                var url = IssueLink.BuildUrl(GetVersionString(), Environment.OSVersion.VersionString, kind);
                await Launcher.LaunchUriAsync(new Uri(url));
            }
            catch (Exception ex)
            {
                Debug.Write($"Error opening the issue page: {ex.Message}");
            }
        }

        // Opens the Store review page so users can rate the app (reviews are answered in Partner Center).
        private async void RateButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                bool launched = await Launcher.LaunchUriAsync(new Uri("ms-windows-store://review/?productid=9p9tb8st018k"));
                if (!launched)
                {
                    await Launcher.LaunchUriAsync(new Uri("https://apps.microsoft.com/detail/9p9tb8st018k"));
                }
            }
            catch (Exception ex)
            {
                Debug.Write($"Error opening Store review page: {ex.Message}");
            }
        }

        private static string GetVersionString()
        {
            try
            {
                var v = Windows.ApplicationModel.Package.Current.Id.Version;
                return v.Major + "." + v.Minor + "." + v.Build + "." + v.Revision;
            }
            catch (Exception ex)
            {
                Debug.Write($"Error reading package version: {ex.Message}");
            }
            try
            {
                var asm = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                if (asm != null) return asm.Major + "." + asm.Minor + "." + asm.Build + "." + asm.Revision;
            }
            catch (Exception ex)
            {
                Debug.Write($"Error reading assembly version: {ex.Message}");
            }
            return "1.0.0.0";
        }

        private void Undo_Click(object sender, RoutedEventArgs e)
        {
            if (Editor.CanUndo)
            {
                Editor.Undo();
            }
        }

        private void Redo_Click(object sender, RoutedEventArgs e)
        {
            if (Editor.CanRedo)
            {
                Editor.Redo();
            }
        }

        // The Edit menu accelerators (MainWindow.xaml) are display-only: they show the
        // Ctrl+Z/Y/X/C/V/A hints, but the focused TextBox already runs those actions
        // natively, so suppressing the menu invocation is what avoids running them twice
        // (e.g. pasted text duplicated). Keyboard + mouse still go through the Click handlers.
        private void DisplayOnlyAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
        }

        private void Cut_Click(object sender, RoutedEventArgs e)
        {
            Editor.CutSelectionToClipboard();
        }

        private void Copy_Click(object sender, RoutedEventArgs e)
        {
            Editor.CopySelectionToClipboard();
        }

        private void Paste_Click(object sender, RoutedEventArgs e)
        {
            Editor.PasteFromClipboard();
        }

        // Ctrl+Shift+V: pastes the clipboard text only, so a copy from a browser or Word no
        // longer brings its font and layout into the note.
        private void PastePlain_Click(object sender, RoutedEventArgs e)
        {
            _ = PasteWithoutFormattingAsync();
        }

        private async Task PasteWithoutFormattingAsync()
        {
            try
            {
                var view = Clipboard.GetContent();
                string? text = PlainTextClipboard.PickPlainText(
                    await ReadClipboardTextAsync(view, "StandardTextFormat", "Text"));
                if (!PlainTextClipboard.HasInsertableText(text))
                {
                    return;
                }

                string plain = PlainTextClipboard.Normalize(text);
                // Replacing the selection is what Paste does; the caret follows the text.
                Editor.SelectedText = plain;
                Editor.Focus(FocusState.Programmatic);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error pasting without formatting: {ex.Message}");
            }
        }

        // Text as the source application put it on the clipboard, for one flavor; null when the
        // flavor is absent. Each format needs its own read: GetTextAsync only decodes Text and
        // UnicodeText, which is why the HTML and RTF flavors are never read here.
        private static async Task<PlainTextClipboard.Flavor?> ReadClipboardTextAsync(DataPackageView view, params string[] formatIds)
        {
            foreach (string formatId in formatIds)
            {
                if (!view.Contains(formatId)) continue;
                try
                {
                    return new PlainTextClipboard.Flavor(formatId, await view.GetTextAsync(formatId));
                }
                catch (Exception ex)
                {
                    // A flavor that cannot be decoded falls through to the next one.
                    Debug.Write($"Error reading the {formatId} clipboard flavor: {ex.Message}");
                }
            }
            return null;
        }

        private void SelectAll_Click(object sender, RoutedEventArgs e)
        {
            Editor.SelectAll();
            Editor.Focus(FocusState.Programmatic);
        }

        // Informational dialog: same chrome as the error dialog, without an error title.
        private async Task ShowErrorAsync(string title, string message)
        {
            // ContentDialog requires a valid XamlRoot; skip if the window is not ready yet.
            if (this.Content?.XamlRoot == null)
            {
                return;
            }
            var dlg = new ContentDialog
            {
                Title = title,
                Content = message,
                CloseButtonText = "OK",
                RequestedTheme = LoadTheme(),
                XamlRoot = this.Content.XamlRoot
            };
            try
            {
                await dlg.ShowAsync();
            }
            catch (Exception ex)
            {
                // Log dialog failure details for debugging: Console.WriteLine(ex.ToString());
                Debug.Write($"Error showing dialog: {ex.Message}");
            }
        }

        #region Markdown Preview

        // The preview is only available for Markdown files; other files always use the editor.
        private bool IsMarkdownFile()
        {
            try
            {
                if (_currentFile == null) return false;
                if (CommandLineHelper.IsMarkdownPath(_currentFile.Path)) return true;
                return CommandLineHelper.IsMarkdownPath(_currentFile.Name);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error checking markdown file type: {ex.Message}");
                return false;
            }
        }

        // Syncs the View menu, the header toggle and the editor/preview visibility.
        private void UpdateMarkdownViewState()
        {
            bool isMd = IsMarkdownFile();
                            if (MenuPreview != null) MenuPreview.IsEnabled = isMd;
                UpdatePreviewMenuIcon(_showMarkdownPreview);
            if (PreviewToggleButton != null)
                PreviewToggleButton.Visibility = isMd ? Visibility.Visible : Visibility.Collapsed;
            if (!isMd && _showMarkdownPreview)
            {
                SetMarkdownPreview(false);
            }
            else
            {
                if (PreviewToggleButton != null) PreviewToggleButton.IsChecked = _showMarkdownPreview;
            }
        }

        // The View menu item is a plain item (see MainWindow.xaml): its icon shows the
        // state, a check glyph while the preview is on and the eye otherwise. A plain item
        // has no toggle state for screen readers, so the state is also part of its name.
        private void UpdatePreviewMenuIcon(bool active)
        {
            if (MenuPreviewIcon != null)
                MenuPreviewIcon.Glyph = active ? "\uE73E" : "\uE890";
            if (MenuPreview != null)
                AutomationProperties.SetName(MenuPreview,
                    S("menu.preview") + ", " + (active ? S("common.on") : S("common.off")));
        }

        private void SetMarkdownPreview(bool show)
        {
            if (show && !IsMarkdownFile()) return;
            _showMarkdownPreview = show;
            try
            {
                if (show) RenderMarkdownPreview();
                Editor.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
                MarkdownPreviewHost.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                if (PreviewToggleButton != null) PreviewToggleButton.IsChecked = show;
                UpdatePreviewMenuIcon(show);
                // The edit menu targets the hidden editor, so disable it while previewing.
                if (MenuEdit != null) MenuEdit.IsEnabled = !show;
                // Go to line moves the caret in the editor, which is hidden while previewing,
                // and the timestamp is inserted there too; the Edit menu already carries the
                // paste commands.
                if (MenuGoToLine != null) MenuGoToLine.IsEnabled = !show;
                if (MenuTimeDate != null) MenuTimeDate.IsEnabled = !show;
                if (MenuPastePlain != null) MenuPastePlain.IsEnabled = !show;
            }
            catch (Exception ex)
            {
                Debug.Write($"Error toggling markdown preview: {ex.Message}");
            }
            UpdateCaretInfo();
        }

        // Threshold above which a synchronous preview render is logged (ms). The render
        // runs on the UI thread on purpose — instant for note-sized documents — but a
        // very large document must stay visible instead of silently freezing the app.
        private const int SlowPreviewRenderMs = 200;

        // Builds the native preview content from the current document. Synchronous on
        // purpose: parsing and building paragraphs is instant for note-sized documents,
        // and there is no browser process to keep alive anymore.
        private void RenderMarkdownPreview()
        {
            try
            {
                bool light = (this.Content as FrameworkElement)?.ActualTheme != ElementTheme.Dark;
                var clock = Stopwatch.StartNew();
                var blocks = MarkdownPreviewModel.Parse(Editor.Text ?? string.Empty);
                MarkdownPreviewBuilder.Fill(MarkdownPreview, blocks, light);
                clock.Stop();
                if (clock.ElapsedMilliseconds > SlowPreviewRenderMs)
                {
                    Debug.Write(
                        $"Markdown preview slow: {clock.ElapsedMilliseconds} ms for {Editor.Text?.Length ?? 0} chars");
                }
            }
            catch (Exception ex)
            {
                Debug.Write($"Error rendering Markdown preview: {ex.Message}");
            }
        }

        // Ctrl+A in the preview selects the whole document (RichTextBlock has no built-in
        // SelectAll; TextPointer-based selection spans every block).
        private void SelectAllInPreview()
        {
            try
            {
                MarkdownPreview.Select(MarkdownPreview.ContentStart, MarkdownPreview.ContentEnd);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error selecting preview text: {ex.Message}");
            }
        }

        private void MenuPreview_Click(object sender, RoutedEventArgs e)
        {
            SetMarkdownPreview(!_showMarkdownPreview);
        }

        private void PreviewToggleButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleButton button) SetMarkdownPreview(button.IsChecked == true);
        }

        #endregion

        #region File Activation

        // Single open path shared by the picker, the recent files, drag & drop and the
        // file activation: size guard, encoding-aware read, recent list. The file opens in
        // its own tab, or its existing tab comes forward when it is already open.
        public async Task OpenFileFromStorageFileAsync(StorageFile file)
        {
            try
            {
                // Reject the sizes a plain TextBox cannot handle smoothly before loading:
                // the re-wrap and the caret scan are O(document).
                var properties = await file.GetBasicPropertiesAsync();
                if (properties.Size > (ulong)MaxOpenFileBytes)
                {
                    await ShowErrorAsync(S("error.readFile"), string.Format(S("error.fileTooLarge"), MaxOpenFileMb));
                    return;
                }

                // Already open in a tab: bring that tab forward instead of loading a copy.
                if (ActivateTabForPath(file.Path))
                {
                    Editor.Focus(FocusState.Programmatic);
                    return;
                }

                var buffer = await FileIO.ReadBufferAsync(file);
                var bytes = new byte[(int)buffer.Length];
                if (bytes.Length > 0)
                {
                    DataReader.FromBuffer(buffer).ReadBytes(bytes);
                }
                var (text, encoding) = TextFileCodec.Decode(bytes);

                // Another open may have added the file while the bytes were read.
                if (ActivateTabForPath(file.Path)) return;

                // Files open in their own tab; only an untouched untitled tab is reused.
                // The current document stays open with its unsaved changes.
                if (!IsActiveTabPristine())
                {
                    SaveDraft();
                    CaptureActiveTab();
                    _tabs.AddAfterActive(new DocumentTab());
                    ApplyActiveTabToUi();
                }

                _currentFileEncoding = encoding;
                _currentFileLineEnding = TextFileCodec.DetectLineEnding(text);
                _currentFile = file;
                AddToRecentFiles(file);
                // Outside edits to this document are reported from now on.
                WatchCurrentFile();
                SetEditorText(text);
                MarkClean();
                // The opened file's encoding and line endings are now the save format.
                UpdateFormatText();
                // The file just opened is the one the next plain launch reopens; the caret is
                // recorded after the text, so it belongs to this document and not the previous
                // one (the resume path restores the older position right after).
                RememberSession(FindRecentToken(file.Path), file.Path);
                // Work this file never received (a crash before the save) is offered here:
                // the draft is tied to the file, so no other document can claim it.
                await OfferDraftRestoreAsync();
            }
            catch (Exception ex)
            {
                await ShowErrorAsync(S("error.readFile"), ex.Message);
            }
        }

        // Opens a file named on the command line. No StorageFile is at hand there, so it is
        // resolved from its path first; the shared open path still runs the size guard, the
        // encoding detection, the recent-files update and the tab handling.
        public async Task OpenFileFromPathAsync(string path)
        {
            try
            {
                if (!CommandLineHelper.IsSupportedPath(path)) return;
                var file = await StorageFile.GetFileFromPathAsync(path);
                await OpenFileFromStorageFileAsync(file);
            }
            catch (Exception ex)
            {
                await ShowErrorAsync(S("error.readFile"), ex.Message);
            }
        }

        // Accepts files dragged from Explorer (and other shell sources) onto the window.
        private void RegisterFileDrop()
        {
            RootGrid.DragOver += RootGrid_DragOver;
            RootGrid.Drop += RootGrid_Drop;
        }

        private void RootGrid_DragOver(object sender, DragEventArgs e)
        {
            bool accepted = false;
            try
            {
                accepted = e.DataView.Contains(StandardDataFormats.StorageItems);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error inspecting drag payload: {ex.Message}");
            }
            e.AcceptedOperation = accepted ? DataPackageOperation.Copy : DataPackageOperation.None;
            if (accepted)
            {
                e.Handled = true;
            }
        }

        private async void RootGrid_Drop(object sender, DragEventArgs e)
        {
            try
            {
                if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
                var items = await e.DataView.GetStorageItemsAsync();

                StorageFile? file = null;
                foreach (var item in items)
                {
                    if (item is StorageFile candidate && IsSupportedTextFile(candidate))
                    {
                        file = candidate;
                        break;
                    }
                }
                if (file == null) return;

                // The shared open path keeps the current document in its tab and opens
                // the dropped file in its own tab (or switches to it when already open).
                await OpenFileFromStorageFileAsync(file);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error opening dropped file: {ex.Message}");
            }
        }

        // Only the text documents the editor can safely open (plain-text formats).
        private static bool IsSupportedTextFile(StorageFile file)
        {
            return CommandLineHelper.IsSupportedPath(file.Name);
        }

        private static string ExtensionLabel(string extension)
        {
            string name = extension.TrimStart('.').ToUpperInvariant();
            return $"{name} ({extension})";
        }

        #endregion
    }
}
