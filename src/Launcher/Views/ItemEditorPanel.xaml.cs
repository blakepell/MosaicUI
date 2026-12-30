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
using Microsoft.Win32;

namespace Launcher.Views;

/// <summary>
/// Edits everything about one item in the <see cref="LauncherEditorWindow"/>: its properties and, for a script, its source
/// code. The item changes only when the user saves.
/// </summary>
public partial class ItemEditorPanel : UserControl
{
    private readonly AppSettings _settings;
    private readonly Func<CommonDialog, bool> _showDialog;
    private PropertiesPanel _properties;

    /// <summary>
    /// The item as it was when its properties were last shown or saved.
    /// </summary>
    private LaunchItem _baseline;

    private string _address = "";
    private bool _isUpdateQueued;

    /// <param name="item">The item to edit.</param>
    /// <param name="settings">The launcher's settings.</param>
    /// <param name="scripts">Supplies the environment that scripts run in.</param>
    /// <param name="showDialog">Shows a Windows dialog and returns whether the user confirmed it.</param>
    public ItemEditorPanel(LaunchItem item, AppSettings settings, ScriptHost scripts, Func<CommonDialog, bool> showDialog)
    {
        _settings = settings;
        _showDialog = showDialog;
        this.Item = item;
        this.InitializeComponent();
        this.ShowProperties();

        if (this.IsScript)
        {
            Editor.Environment = scripts.Environment;
            Editor.Text = item.Script;
            Editor.MarkSaved();
            Editor.SaveTextAsync = this.SaveScriptAsync;
            Editor.PrepareScript = text => ScriptArguments.Apply(text, ArgumentsField.Text);
        }
        else
        {
            ScriptArea.Visibility = Splitter.Visibility = Visibility.Collapsed;
            Grid.SetColumn(PropertiesCard, 0);
            Grid.SetColumnSpan(PropertiesCard, 3);
        }

        item.PropertyChanged += this.Item_OnPropertyChanged;
    }

    /// <summary>
    /// Occurs after properties were saved. The value is a copy of the item with its earlier properties.
    /// </summary>
    public event EventHandler<LaunchItem>? PropertiesSaved;

    /// <summary>
    /// Occurs after the script was saved.
    /// </summary>
    public event EventHandler? ScriptSaved;

    /// <summary>
    /// Gets the item that is edited.
    /// </summary>
    public LaunchItem Item { get; }

    /// <summary>
    /// Gets a value that indicates whether the item's script was started here and has not ended.
    /// </summary>
    public bool IsRunning => Editor.IsRunning;

    /// <summary>
    /// Gets a value that indicates whether anything was edited and not saved.
    /// </summary>
    public bool HasChanges => this.HasPropertyChanges || (this.IsScript && Editor.IsModified);

    private bool IsScript => this.Item.Kind == LaunchItemKind.Script;

    private LaunchItem Draft => (LaunchItem)_properties.DataContext;

    // The panel reads a web address only after a pause in the typing, so its text can be newer than the draft.
    private bool HasPropertyChanges => !HasSameProperties(this.Draft, _baseline)
                                       || (WebsiteIcons.IsWebsite(_baseline.Target) && _properties.TargetField.Text != _address);

    /// <summary>
    /// Saves the properties and the script if they changed.
    /// </summary>
    /// <returns>Whether everything is saved. It is <see langword="false"/> when a property is not valid.</returns>
    public bool Save()
    {
        if (this.HasPropertyChanges)
        {
            _properties.SaveButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            if (this.HasPropertyChanges)
            {
                return false;
            }
        }

        if (this.IsScript && Editor.IsModified)
        {
            // This ends before it returns, because the script is only copied to the item.
            _ = Editor.SaveAsync();
        }

        return true;
    }

    /// <summary>
    /// Stops the script and releases the item. The panel cannot be used after this.
    /// </summary>
    public void Close()
    {
        this.Item.PropertyChanged -= this.Item_OnPropertyChanged;
        Editor.Stop();
    }

    /// <summary>
    /// Returns whether two items have the same values for every property that <see cref="LaunchItem.ApplyDraft"/> copies.
    /// </summary>
    private static bool HasSameProperties(LaunchItem first, LaunchItem second)
    {
        return Read(first).Equals(Read(second));

        static object Read(LaunchItem x) => (x.Kind, x.Pinned, x.Name, x.Alias, x.MacroKey, x.Target, x.Arguments, x.WorkingDirectory,
            x.WindowState, x.RunAsAdministrator, x.IconLocation, x.CustomIcon);
    }

    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(_properties), nameof(_baseline))]
    private void ShowProperties()
    {
        _baseline = this.Item.CreateDraft();
        _properties = new PropertiesPanel(this.Item, _settings, _showDialog);
        _address = _properties.TargetField.Text;
        _properties.Finished += this.Properties_OnFinished;

        // The panel stays open here, so canceling only puts the saved values back.
        if (((Panel)_properties.SaveButton.Parent).Children.OfType<Button>().FirstOrDefault(x => x != _properties.SaveButton) is { } cancel)
        {
            cancel.Content = "Revert";
        }

        PropertiesHost.Content = _properties;
    }

    private void Properties_OnFinished(object? sender, bool isSaved)
    {
        if (!isSaved)
        {
            this.ShowProperties();
            return;
        }

        var earlier = _baseline;
        _baseline = this.Item.CreateDraft();
        _address = _properties.TargetField.Text;

        // Web addresses have other fields than programs.
        if (WebsiteIcons.IsWebsite(earlier.Target) != WebsiteIcons.IsWebsite(this.Item.Target))
        {
            this.ShowProperties();
        }

        if (!HasSameProperties(earlier, this.Item))
        {
            this.PropertiesSaved?.Invoke(this, earlier);
        }
    }

    private Task SaveScriptAsync(string text, CancellationToken cancellationToken)
    {
        this.Item.Script = text;
        this.ScriptSaved?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    private void Item_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Saving changes several properties, one after the other.
        if (!_isUpdateQueued)
        {
            _isUpdateQueued = true;
            this.Dispatcher.BeginInvoke(this.UpdateFromItem);
        }
    }

    /// <summary>
    /// Shows what was changed elsewhere, such as the name in the tree or the script in its own editor, without discarding
    /// what the user is editing here.
    /// </summary>
    private void UpdateFromItem()
    {
        _isUpdateQueued = false;

        if (!HasSameProperties(this.Item, _baseline))
        {
            if (!this.HasPropertyChanges)
            {
                this.ShowProperties();
            }
            else
            {
                if (this.Draft.Name == _baseline.Name)
                {
                    this.Draft.Name = this.Item.Name;
                }

                _baseline = this.Item.CreateDraft();
            }
        }

        if (this.IsScript && !Editor.IsModified && Editor.Text != this.Item.Script)
        {
            Editor.Text = this.Item.Script;
            Editor.MarkSaved();
        }
    }

    private void ArgumentsField_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            // Enter would otherwise save the properties.
            e.Handled = true;
            if (Editor.RunCommand.CanExecute(null))
            {
                Editor.RunCommand.Execute(null);
            }
        }
    }
}
