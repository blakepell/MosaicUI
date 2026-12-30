/*
 * Mosaic UI for WPF
 *
 * @project lead      : Blake Pell
 * @website           : https://www.blakepell.com
 * @website           : https://www.apexgate.net
 * @copyright         : Copyright (c), 2023-2026 All rights reserved.
 * @license           : MIT - https://opensource.org/license/mit/
 */

using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using ICSharpCode.AvalonEdit.Editing;
using Mosaic.UI.Wpf.Controls;
using MessageBox = Mosaic.UI.Wpf.Controls.MessageBox;

namespace Launcher.Views;

/// <summary>
/// Shows all of the launcher's items in a tree and edits the one that is selected.
/// </summary>
public partial class LauncherEditorWindow : Window
{
    private readonly AppSettings _settings;
    private readonly ScriptHost _scripts;
    private readonly Action<LaunchItem?> _changed;

    // An editor is kept while it has changes that are not saved, or a script that still runs.
    private readonly Dictionary<LaunchItem, ItemEditorPanel> _editors = [];
    private readonly Stack<(string Description, Action Action)> _undo = new();
    private (LaunchItem Item, string Name)? _renaming;

    // The items that match the filter, and the folders that the filter opened.
    private IReadOnlyList<LaunchItem> _matches = [];
    private readonly HashSet<LaunchItem> _openedFolders = [];

    /// <summary>
    /// Shows a row of the tree when <see cref="VisibleItems"/> has its item.
    /// </summary>
    public static readonly IMultiValueConverter RowVisibility = new RowVisibilityConverter();

    /// <summary>
    /// Identifies the <see cref="VisibleItems"/> dependency property.
    /// </summary>
    public static readonly DependencyProperty VisibleItemsProperty = DependencyProperty.Register(
        nameof(VisibleItems), typeof(IReadOnlySet<LaunchItem>), typeof(LauncherEditorWindow), new PropertyMetadata(null));

    /// <param name="settings">The settings with the items to edit.</param>
    /// <param name="scripts">Supplies the environment that scripts run in.</param>
    /// <param name="changed">
    /// Called after items changed, to update the launcher and save. It receives the item when that was pinned or unpinned.
    /// </param>
    public LauncherEditorWindow(AppSettings settings, ScriptHost scripts, Action<LaunchItem?> changed)
    {
        _settings = settings;
        _scripts = scripts;
        _changed = changed;
        this.InitializeComponent();
        this.DataContext = settings;
        this.Width = Math.Max(this.MinWidth, Math.Min(this.Width, SystemParameters.WorkArea.Width - 40));
        this.Height = Math.Max(this.MinHeight, Math.Min(this.Height, SystemParameters.WorkArea.Height - 40));
        this.Loaded += (_, _) => this.Dispatcher.BeginInvoke(() => this.SelectItem(this.Items.FirstOrDefault()), DispatcherPriority.ContextIdle);
    }

    /// <summary>
    /// Gets the items that the filter shows in the tree, or <see langword="null"/> when it shows all of them.
    /// </summary>
    public IReadOnlySet<LaunchItem>? VisibleItems
    {
        get => (IReadOnlySet<LaunchItem>?)this.GetValue(VisibleItemsProperty);
        private set => this.SetValue(VisibleItemsProperty, value);
    }

    private ObservableCollection<LaunchItem> Items => _settings.Items;

    private LaunchItem? SelectedItem => Tree.SelectedItem as LaunchItem;

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel)
        {
            return;
        }

        // A box updates its property when it loses the focus.
        this.CommitText();
        var changed = _editors.Values.Where(x => x.HasChanges && this.HasItem(x.Item)).ToList();
        if (changed.Count == 0)
        {
            return;
        }

        if (this.WindowState == WindowState.Minimized)
        {
            this.WindowState = WindowState.Normal;
        }

        this.Activate();
        var names = changed.Count == 1 ? changed[0].Item.Name : $"{changed.Count} items";
        var answer = MessageBox.Show(this, $"Save the changes to {names}?", this.Title, MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question, MessageBoxResult.Yes);

        if (answer == MessageBoxResult.Yes)
        {
            foreach (var editor in changed)
            {
                if (!editor.Save())
                {
                    // Show the item whose properties are not valid. Saving again moves the focus to the wrong one.
                    e.Cancel = true;
                    this.SelectItem(editor.Item);
                    this.Dispatcher.BeginInvoke(() => editor.Save(), DispatcherPriority.ContextIdle);
                    Status.Text = $"{editor.Item.Name} could not be saved. Check its properties.";
                    return;
                }
            }
        }
        else
        {
            e.Cancel = answer != MessageBoxResult.No;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        foreach (var editor in _editors.Values)
        {
            editor.Close();
        }

        // The items outlive this window, and the tree's containers listen to them.
        Tree.ItemsSource = null;
        _editors.Clear();
        _undo.Clear();
    }

    #region Selection

    private void Tree_OnSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        var item = this.SelectedItem;
        this.UpdateDeleteButton();
        Placeholder.Visibility = item is null ? Visibility.Visible : Visibility.Collapsed;

        if (EditorHost.Content is ItemEditorPanel previous && previous.Item != item && !previous.HasChanges && !previous.IsRunning)
        {
            previous.Close();
            _editors.Remove(previous.Item);
        }

        EditorHost.Content = item is null ? null : this.GetEditor(item);
    }

    private ItemEditorPanel GetEditor(LaunchItem item)
    {
        if (!_editors.TryGetValue(item, out var editor))
        {
            editor = new ItemEditorPanel(item, _settings, _scripts, dialog => dialog.ShowDialog(this) == true);
            editor.PropertiesSaved += (_, earlier) => this.PropertiesChanged(item, earlier);
            editor.ScriptSaved += (_, _) =>
            {
                Status.Text = $"Saved the script of {item.Name} at {DateTime.Now:t}.";
                _changed(null);
            };
            _editors.Add(item, editor);
        }

        return editor;
    }

    /// <summary>
    /// Selects an item, opens the folder it is in, and gives it the keyboard focus. The filter is cleared when it hides
    /// the item.
    /// </summary>
    private void SelectItem(LaunchItem? item)
    {
        if (item is not null && !this.IsShown(item))
        {
            FilterInput.Clear();
        }

        if (item is null)
        {
            Tree.Focus();
        }
        else if (this.GetContainer(item) is { } container)
        {
            container.IsSelected = true;
            container.BringIntoView();
            container.Focus();
        }
    }

    private TreeViewItem? GetContainer(LaunchItem item)
    {
        // Containers for new items are created by the next layout.
        Tree.UpdateLayout();
        if (LauncherLibrary.FindFolder(this.Items, item) is not { } folder)
        {
            return Tree.ItemContainerGenerator.ContainerFromItem(item) as TreeViewItem;
        }

        if (Tree.ItemContainerGenerator.ContainerFromItem(folder) is not TreeViewItem parent)
        {
            return null;
        }

        parent.IsExpanded = true;
        Tree.UpdateLayout();
        return parent.ItemContainerGenerator.ContainerFromItem(item) as TreeViewItem;
    }

    private bool HasItem(LaunchItem item) => this.Items.Contains(item) || LauncherLibrary.FindFolder(this.Items, item) is not null;

    #endregion

    #region Filter

    private bool IsShown(LaunchItem item) => this.VisibleItems?.Contains(item) != false;

    private void UpdateDeleteButton() => DeleteButton.IsEnabled = this.SelectedItem is { } item && this.IsShown(item);

    private void FilterInput_OnTextChanged(object sender, TextChangedEventArgs e)
    {
        this.ApplyFilter();

        // Open the folders with matches, and close them again when they have none or the filter is cleared.
        foreach (var folder in this.Items.Where(x => x.IsFolder))
        {
            if (Tree.ItemContainerGenerator.ContainerFromItem(folder) is not TreeViewItem row)
            {
                continue;
            }

            if (folder.Items.Any(_matches.Contains))
            {
                if (!row.IsExpanded)
                {
                    row.IsExpanded = true;
                    _openedFolders.Add(folder);
                }
            }
            else if (_openedFolders.Remove(folder) && !(this.SelectedItem is { } item && folder.Items.Contains(item)))
            {
                // Closing the folder of the selected item would select the folder.
                row.IsExpanded = false;
            }
        }

        if (this.VisibleItems is null && this.SelectedItem is { } selected)
        {
            this.GetContainer(selected)?.BringIntoView();
        }
    }

    private void ApplyFilter()
    {
        this.VisibleItems = LauncherLibrary.Filter(this.Items, FilterInput.Text, out _matches);
        NoMatches.Visibility = this.VisibleItems is { Count: 0 } ? Visibility.Visible : Visibility.Collapsed;
        this.UpdateDeleteButton();
    }

    private void FilterInput_OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Down)
        {
            if ((this.VisibleItems is null ? this.SelectedItem ?? this.Items.FirstOrDefault() : _matches.FirstOrDefault()) is { } item)
            {
                this.SelectItem(item);
            }

            // Enter would also press the Save button of the properties.
            e.Handled = true;
        }
    }

    private sealed class RowVisibilityConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture) =>
            values is [LaunchItem item, IReadOnlySet<LaunchItem> visible] && !visible.Contains(item) ? Visibility.Collapsed : Visibility.Visible;

        public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    #endregion

    #region Keyboard

    private void Window_OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control)
        {
            return;
        }

        if (e.Key == Key.S && EditorHost.Content is ItemEditorPanel editor)
        {
            this.CommitText();
            editor.Save();
            e.Handled = true;
        }
        else if (e.Key == Key.Z && Keyboard.FocusedElement is not (TextBoxBase or TextArea))
        {
            // Text boxes and the script editor undo their own text.
            this.Undo();
            e.Handled = true;
        }
    }

    private void Tree_OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox box && e.Key is Key.Add or Key.Subtract or Key.Multiply)
        {
            // The tree uses these keys of the number pad to open and close folders, even while a name is edited.
            box.SelectedText = e.Key switch { Key.Add => "+", Key.Subtract => "-", _ => "*" };
            box.CaretIndex = box.SelectionStart + box.SelectionLength;
            e.Handled = true;
            return;
        }

        if (e.OriginalSource is TextBox || Keyboard.Modifiers != ModifierKeys.None
            || this.SelectedItem is not { } item || !this.IsShown(item))
        {
            return;
        }

        switch (e.Key)
        {
            case Key.F2:
                this.StartRenaming(item);
                break;
            case Key.Delete:
                this.DeleteItem(item);
                break;
            case Key.Enter:
                // It would press the Save button of the properties.
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void Tree_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox && e.Key is Key.Enter or Key.Escape && this.SelectedItem is { } item)
        {
            // The control accepted or discarded the name before this event got here.
            this.GetContainer(item)?.Focus();
            e.Handled = true;
        }
    }

    /// <summary>
    /// Updates the property of the text box with the focus, as leaving the box does.
    /// </summary>
    private void CommitText()
    {
        if (FocusManager.GetFocusedElement(this) is not TextBox box)
        {
            return;
        }

        box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        this.FinishRenaming();
    }

    #endregion

    #region Changes

    private void StartRenaming(LaunchItem item)
    {
        if (this.GetContainer(item) is not { } container || FindChild<EditableTextBlock>(container) is not { } name)
        {
            return;
        }

        name.EditMode();

        // The control moves the focus to its box with the same priority, so this comes after it.
        this.Dispatcher.BeginInvoke(() => FindChild<TextBox>(name)?.SelectAll());
    }

    private void Tree_OnGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.OriginalSource is TextBox { DataContext: LaunchItem item } && _renaming is null)
        {
            _renaming = (item, item.Name);
        }
    }

    private void Tree_OnLostFocus(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is TextBox)
        {
            this.FinishRenaming();
        }
    }

    private void FinishRenaming()
    {
        if (_renaming is not var (item, earlier))
        {
            return;
        }

        _renaming = null;
        item.Name = item.Name.Trim();
        if (item.Name.Length == 0)
        {
            item.Name = earlier;
        }

        if (item.Name != earlier)
        {
            this.AddUndo($"Renamed {earlier} to {item.Name}.", () =>
            {
                item.Name = earlier;
                _changed(null);
                this.SelectItem(item);
            });
            _changed(null);
        }
    }

    private void PropertiesChanged(LaunchItem item, LaunchItem earlier)
    {
        var isPinnedChanged = item.Pinned != earlier.Pinned;
        this.AddUndo($"Saved {item.Name} at {DateTime.Now:t}.", () =>
        {
            item.ApplyDraft(earlier);
            _changed(isPinnedChanged ? item : null);
            this.SelectItem(item);
        });
        _changed(isPinnedChanged ? item : null);
    }

    private void DeleteItem(LaunchItem item)
    {
        if (MessageBox.Show(this, LauncherLibrary.GetRemovalQuestion(item), item.IsFolder ? "Remove Folder" : "Remove Item",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes
            || LauncherLibrary.Remove(this.Items, item) is not { } removed)
        {
            this.SelectItem(item);
            return;
        }

        this.AddUndo($"Removed {item.Name}.", () =>
        {
            // Saving a script in its own editor also puts it back.
            if (!this.HasItem(item))
            {
                LauncherLibrary.Restore(this.Items, removed);
                _changed(null);
            }

            this.SelectItem(item);
        });
        _changed(null);

        this.ApplyFilter();
        if (this.VisibleItems is { Count: 0 })
        {
            // That was the last match.
            FilterInput.Clear();
        }

        // Removing the last item of a folder also removes the folder.
        var (siblings, index) = removed.Folder is { } folder
            ? this.Items.Contains(folder) ? (folder.Items, removed.Index) : (this.Items, removed.FolderIndex)
            : (this.Items, removed.Index);
        this.SelectItem(siblings.Skip(index).FirstOrDefault(this.IsShown)
                        ?? siblings.Take(index).LastOrDefault(this.IsShown)
                        ?? this.Items.FirstOrDefault(this.IsShown));
    }

    private void AddUndo(string description, Action action)
    {
        _undo.Push((description, action));
        Status.Text = $"{description} Ctrl+Z undoes this.";
        this.UpdateUndoButton();
    }

    private void Undo()
    {
        if (_undo.TryPop(out var change))
        {
            change.Action();
            Status.Text = $"Undone: {change.Description}";
            this.UpdateUndoButton();
        }
    }

    private void UpdateUndoButton()
    {
        UndoButton.IsEnabled = _undo.Count > 0;
        UndoButton.ToolTip = _undo.TryPeek(out var change) ? $"Undo (Ctrl+Z): {change.Description}" : "Undo (Ctrl+Z)";
    }

    private void Undo_OnClick(object sender, RoutedEventArgs e) => this.Undo();

    private void Delete_OnClick(object sender, RoutedEventArgs e)
    {
        if (this.SelectedItem is { } item)
        {
            this.DeleteItem(item);
        }
    }

    #endregion

    private static T? FindChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as T ?? FindChild<T>(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
