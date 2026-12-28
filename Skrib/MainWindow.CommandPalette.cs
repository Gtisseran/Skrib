using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Windows.System;

namespace Skrib
{
    // Command palette half of MainWindow: the overlay, its filter and its keyboard
    // navigation. The commands call the same handlers as the menus and the settings
    // page, so no action is duplicated here.
    public sealed partial class MainWindow
    {
        #region Command Palette

        // Filtered commands in display order, matching the flattened ListView order.
        private List<CommandPaletteItem> _paletteResults = new();

        // Element that had the focus when the palette opened, focused again on close.
        private Control? _paletteReturnFocus;

        private bool IsCommandPaletteOpen => CommandPaletteOverlay.Visibility == Visibility.Visible;

        private void CommandPaletteButton_Click(object sender, RoutedEventArgs e)
        {
            ToggleCommandPalette();
        }

        // Toggles the palette from the button and the Ctrl+Shift+P shortcut.
        private void ToggleCommandPalette()
        {
            if (IsCommandPaletteOpen) CloseCommandPalette();
            else OpenCommandPalette();
        }

        private void OpenCommandPalette()
        {
            if (IsCommandPaletteOpen)
            {
                CommandPaletteSearch.Focus(FocusState.Programmatic);
                return;
            }

            try
            {
                _paletteReturnFocus = FocusManager.GetFocusedElement(RootGrid.XamlRoot) as Control;
            }
            catch (Exception ex)
            {
                Debug.Write($"Error reading the focused element: {ex.Message}");
                _paletteReturnFocus = null;
            }

            // Clear the query before showing the overlay, so TextChanged does not
            // rebuild the results a second time for an overlay that is not visible yet.
            CommandPaletteSearch.Text = string.Empty;
            CommandPaletteOverlay.Visibility = Visibility.Visible;
            RefreshCommandPalette();
            AnimateCommandPaletteIn();
            CommandPaletteSearch.Focus(FocusState.Programmatic);
        }

        private void CloseCommandPalette()
        {
            if (!IsCommandPaletteOpen) return;
            CommandPaletteOverlay.Visibility = Visibility.Collapsed;

            var target = _paletteReturnFocus;
            _paletteReturnFocus = null;
            try
            {
                if (target != null && target.IsLoaded && target.Focus(FocusState.Programmatic)) return;
                if (MainView.Visibility == Visibility.Visible) Editor.Focus(FocusState.Programmatic);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error restoring focus after the command palette: {ex.Message}");
            }
        }

        // Subtle entrance: the scrim fades in while the panel slides down a few pixels.
        // Skipped when the system has animations turned off.
        private void AnimateCommandPaletteIn()
        {
            try
            {
                if (!new Windows.UI.ViewManagement.UISettings().AnimationsEnabled) return;
                var duration = new Duration(TimeSpan.FromMilliseconds(140));

                var fadeIn = new DoubleAnimation
                {
                    From = 0,
                    To = 1,
                    Duration = duration,
                    EnableDependentAnimation = true,
                };
                Storyboard.SetTarget(fadeIn, CommandPaletteOverlay);
                Storyboard.SetTargetProperty(fadeIn, "Opacity");

                var slideIn = new DoubleAnimation
                {
                    From = -10,
                    To = 0,
                    Duration = duration,
                    EnableDependentAnimation = true,
                };
                Storyboard.SetTarget(slideIn, CommandPalettePanelTransform);
                Storyboard.SetTargetProperty(slideIn, "Y");

                var storyboard = new Storyboard();
                storyboard.Children.Add(fadeIn);
                storyboard.Children.Add(slideIn);
                storyboard.Begin();
            }
            catch (Exception ex)
            {
                Debug.Write($"Error animating the command palette: {ex.Message}");
            }
        }

        // The catalog with the toggle titles matching the current state, so the palette
        // offers "Disable word wrap" while wrapping is on and "Enable" while it is off.
        private List<CommandPaletteCommand> CurrentPaletteCommands()
        {
            bool wrapOn = WordWrapToggle.IsOn;
            bool previewOn = _showMarkdownPreview;
            var commands = new List<CommandPaletteCommand>(CommandPaletteModel.Catalog.Count);
            foreach (var command in CommandPaletteModel.Catalog)
            {
                commands.Add(command.Id switch
                {
                    "wordWrap" => command with
                    {
                        TitleId = wrapOn ? "palette.command.wordWrap.off" : "palette.command.wordWrap.on",
                    },
                    "preview" => command with
                    {
                        TitleId = previewOn ? "palette.command.preview.off" : "palette.command.preview.on",
                    },
                    _ => command,
                });
            }
            return commands;
        }

        // Rebuilds the results for the current query: localized titles, filtered and
        // grouped by category. Selects the first match, or shows the empty message.
        private void RefreshCommandPalette()
        {
            if (!IsCommandPaletteOpen) return;

            var items = CommandPaletteModel.BuildItems(CurrentPaletteCommands(), S);
            _paletteResults = CommandPaletteModel.Filter(items, CommandPaletteSearch.Text);
            var groups = CommandPaletteModel.Group(_paletteResults);
            CommandPaletteList.ItemsSource = new CollectionViewSource
            {
                IsSourceGrouped = true,
                Source = groups,
            }.View;

            bool empty = _paletteResults.Count == 0;
            CommandPaletteEmptyText.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            CommandPaletteList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;

            if (empty)
            {
                SetCommandPaletteStatus(S("palette.noResults"));
                return;
            }

            var first = _paletteResults[0];
            CommandPaletteList.SelectedItem = first;
            CommandPaletteList.ScrollIntoView(first);
            SetCommandPaletteStatus(FormatPaletteSelection(first));
        }

        // The live-region sentence announced by a screen reader (and shown in the footer):
        // the command's category, then its title, e.g. "File: New document".
        private string FormatPaletteSelection(CommandPaletteItem item)
        {
            return string.Format(S("palette.selected"), item.Category, item.Title);
        }

        // Updates the footer sentence and raises LiveRegionChanged explicitly: a WinUI
        // TextBlock does not raise the event on its own when its text changes, so a
        // screen reader (Narrator) would stay silent without this call.
        private void SetCommandPaletteStatus(string text)
        {
            if (CommandPaletteStatusText.Text == text) return;
            CommandPaletteStatusText.Text = text;
            try
            {
                var peer = FrameworkElementAutomationPeer.FromElement(CommandPaletteStatusText)
                    ?? FrameworkElementAutomationPeer.CreatePeerForElement(CommandPaletteStatusText);
                peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            }
            catch (Exception ex)
            {
                Debug.Write($"Error raising the command palette live region: {ex.Message}");
            }
        }

        private void CommandPaletteSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            RefreshCommandPalette();
        }

        // Focus stays in the search field, so arrows, Enter and Escape are handled here
        // before the TextBox consumes them.
        private void CommandPaletteSearch_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            switch (e.Key)
            {
                case VirtualKey.Down:
                    MoveCommandPaletteSelection(1);
                    e.Handled = true;
                    break;
                case VirtualKey.Up:
                    MoveCommandPaletteSelection(-1);
                    e.Handled = true;
                    break;
                case VirtualKey.Enter:
                    ActivateCommandPaletteSelection();
                    e.Handled = true;
                    break;
                case VirtualKey.Escape:
                    CloseCommandPalette();
                    e.Handled = true;
                    break;
                case VirtualKey.Tab:
                    // Keep Tab in the search field: the controls behind the overlay
                    // must not take the focus while the palette is open.
                    e.Handled = true;
                    break;
            }
        }

        private void MoveCommandPaletteSelection(int step)
        {
            if (_paletteResults.Count == 0) return;
            int current = CommandPaletteList.SelectedItem is CommandPaletteItem selected
                ? _paletteResults.IndexOf(selected)
                : -1;
            int next;
            if (current < 0) next = step > 0 ? 0 : _paletteResults.Count - 1;
            else next = Math.Clamp(current + step, 0, _paletteResults.Count - 1);
            if (next == current) return;

            var item = _paletteResults[next];
            CommandPaletteList.SelectedItem = item;
            CommandPaletteList.ScrollIntoView(item);
        }

        private void CommandPaletteList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CommandPaletteList.SelectedItem is CommandPaletteItem item)
            {
                SetCommandPaletteStatus(FormatPaletteSelection(item));
            }
        }

        private void ActivateCommandPaletteSelection()
        {
            if (CommandPaletteList.SelectedItem is CommandPaletteItem item) InvokePaletteItem(item);
        }

        private void CommandPaletteList_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is CommandPaletteItem item) InvokePaletteItem(item);
        }

        private void InvokePaletteItem(CommandPaletteItem item)
        {
            CloseCommandPalette();
            ExecutePaletteCommand(item.Id);
        }

        // Clicking the dimmed area outside the panel closes the palette.
        private void CommandPaletteOverlay_Tapped(object sender, TappedRoutedEventArgs e)
        {
            CloseCommandPalette();
        }

        private void CommandPalettePanel_Tapped(object sender, TappedRoutedEventArgs e)
        {
            e.Handled = true;
        }

        // Runs the existing menu/settings handler for the command id: the palette never
        // re-implements an action.
        private void ExecutePaletteCommand(string id)
        {
            var args = new RoutedEventArgs();
            switch (id)
            {
                case "new":
                    NewTab_Click(this, args);
                    break;
                case "open":
                    OpenFile_Click(this, args);
                    break;
                case "save":
                    SaveFile_Click(this, args);
                    break;
                case "saveAs":
                    SaveAsFile_Click(this, args);
                    break;
                case "undo":
                    Undo_Click(this, args);
                    break;
                case "redo":
                    Redo_Click(this, args);
                    break;
                case "find":
                    MenuSearch_Click(this, args);
                    break;
                case "replace":
                    MenuReplace_Click(this, args);
                    break;
                case "wordWrap":
                    // Raising Toggled through the setting runs the same handler as the switch.
                    WordWrapToggle.IsOn = !WordWrapToggle.IsOn;
                    break;
                case "preview":
                    MenuPreview_Click(this, args);
                    break;
                case "zoomIn":
                    ZoomIn_Click(this, args);
                    break;
                case "zoomOut":
                    ZoomOut_Click(this, args);
                    break;
                case "zoomReset":
                    ZoomReset_Click(this, args);
                    break;
                case "themeLight":
                    ThemeComboBox.SelectedIndex = 0;
                    break;
                case "themeDark":
                    ThemeComboBox.SelectedIndex = 1;
                    break;
                case "themeSystem":
                    ThemeComboBox.SelectedIndex = 2;
                    break;
                case "settings":
                    SettingsButton_Click(this, args);
                    // The palette restored the focus to the control it had before opening,
                    // which is now hidden: move the focus into the settings page instead.
                    BackButton.Focus(FocusState.Programmatic);
                    break;
            }
        }

        #endregion
    }
}
