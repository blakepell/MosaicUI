/*
 * Mosaic UI for WPF
 *
 * @project lead      : Blake Pell
 * @website           : https://www.blakepell.com
 * @website           : https://www.apexgate.net
 * @copyright         : Copyright (c), 2023-2026 All rights reserved.
 * @license           : MIT - https://opensource.org/license/mit/
 */

using System.Text.Json.Serialization;

namespace Launcher.Models;

/// <summary>
/// Specifies what a launch item opens.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<LaunchItemKind>))]
public enum LaunchItemKind
{
    /// <summary>
    /// A program, document, directory, or web address that Windows can open.
    /// </summary>
    File,

    /// <summary>
    /// An installed app that is identified by its application user model ID, such as a Microsoft Store app.
    /// </summary>
    App,

    /// <summary>
    /// A group of other launch items.
    /// </summary>
    Folder,

    /// <summary>
    /// A Mosaic script that the launcher runs itself.
    /// </summary>
    Script,

    /// <summary>
    /// The launcher's own command that edits an item. It is only a search result and is never saved.
    /// </summary>
    EditCommand,

    /// <summary>
    /// A reusable command supplied by the launcher and shown only in search.
    /// </summary>
    BuiltInCommand
}

/// <summary>
/// Specifies how a program's first window opens.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<LaunchWindowState>))]
public enum LaunchWindowState
{
    Normal,
    Minimized,
    Maximized
}

/// <summary>
/// An entry in the launcher: something to open, or a folder of entries.
/// </summary>
public sealed class LaunchItem : ObservableObject
{
    private const int PreviewCount = 4;

    private ImageSource? _icon;
    private bool _iconRequested;
    private int _iconVersion;
    private PinnedItemView? _pinnedItems;

    /// <summary>
    /// Initializes a new instance of the <see cref="LaunchItem"/> class.
    /// </summary>
    public LaunchItem()
    {
        this.Items = [];
    }

    public LaunchItemKind Kind
    {
        get;
        set
        {
            if (this.SetProperty(ref field, value))
            {
                this.OnPropertyChanged(nameof(this.IsFolder));
                this.OnPropertyChanged(nameof(this.Description));
            }
        }
    }

    /// <summary>
    /// Shows this item as a tile. Older settings omitted this flag and showed every item.
    /// </summary>
    public bool Pinned { get; set => this.SetProperty(ref field, value); } = true;

    [JsonIgnore]
    internal IBuiltInCommand? Command { get; init; }

    /// <summary>
    /// Gets a value that indicates whether this is only a search result for something the user typed, which is never saved.
    /// </summary>
    [JsonIgnore]
    internal bool IsTyped { get; init; }

    public string Name
    {
        get;
        set
        {
            if (this.SetProperty(ref field, value))
            {
                this.OnPropertyChanged(nameof(this.Summary));
            }
        }
    } = "";

    /// <summary>
    /// Gets or sets an optional second name that searches also find the item by. Folders do not use it.
    /// </summary>
    public string Alias { get; set => this.SetProperty(ref field, value ?? ""); } = "";

    /// <summary>
    /// Gets or sets the keys that open the item while the user works in any program, or <see langword="null"/> when it
    /// has none. Folders do not use it.
    /// </summary>
    [JsonConverter(typeof(OptionalHotKeyJsonConverter))]
    public HotKey? MacroKey { get; set => this.SetProperty(ref field, value); }

    /// <summary>
    /// Gets or sets the path or address to open, or the application user model ID of an app.
    /// </summary>
    public string Target
    {
        get;
        set
        {
            if (this.SetProperty(ref field, value))
            {
                this.OnPropertyChanged(nameof(this.Description));
            }
        }
    } = "";

    /// <summary>
    /// Gets or sets the source code of a script. It is empty for every other kind of item.
    /// </summary>
    public string Script
    {
        get;
        set
        {
            if (this.SetProperty(ref field, value ?? ""))
            {
                this.OnPropertyChanged(nameof(this.Description));
            }
        }
    } = "";

    /// <summary>
    /// Gets or sets the command line arguments that are passed to the target.
    /// </summary>
    public string Arguments { get; set => this.SetProperty(ref field, value); } = "";

    /// <summary>
    /// Gets or sets the directory the program starts in. When it is empty, the target's own directory is used.
    /// </summary>
    public string WorkingDirectory { get; set => this.SetProperty(ref field, value); } = "";

    public LaunchWindowState WindowState { get; set => this.SetProperty(ref field, value); }

    public bool RunAsAdministrator { get; set => this.SetProperty(ref field, value); }

    /// <summary>
    /// Gets or sets the icon that a shortcut chose for itself, as a path that can end with a comma and an icon index.
    /// </summary>
    public string? IconLocation { get; set => this.SetProperty(ref field, value); }

    /// <summary>
    /// Gets or sets the image or icon file the user chose to replace the icon that Windows supplies.
    /// </summary>
    public string? CustomIcon
    {
        get;
        set
        {
            if (this.SetProperty(ref field, value))
            {
                this.OnPropertyChanged(nameof(this.HasCustomIcon));
                this.ReloadIcon();
            }
        }
    }

    /// <summary>
    /// Gets or sets how many times the item was launched.
    /// </summary>
    public int LaunchCount
    {
        get;
        set
        {
            if (this.SetProperty(ref field, value))
            {
                this.OnPropertyChanged(nameof(this.Summary));
            }
        }
    }

    /// <summary>
    /// Gets or sets when the item was last launched, or <see langword="null"/> when it never was.
    /// </summary>
    public DateTimeOffset? LastLaunched
    {
        get;
        set
        {
            if (this.SetProperty(ref field, value))
            {
                this.OnPropertyChanged(nameof(this.Summary));
            }
        }
    }

    public DateTimeOffset DateAdded { get; set; } = DateTimeOffset.Now;

    /// <summary>
    /// Gets or sets the contents of a folder. It is empty for every other kind of item.
    /// </summary>
    public ObservableCollection<LaunchItem> Items
    {
        get;
        set
        {
            if (field is not null)
            {
                field.CollectionChanged -= this.Items_OnCollectionChanged;
            }

            _pinnedItems = null;
            field = value ?? [];
            field.CollectionChanged += this.Items_OnCollectionChanged;
            this.Items_OnCollectionChanged(null, null);
        }
    }

    /// <summary>
    /// Gets the item that an edit command edits, or <see langword="null"/> when the user has not typed which one yet.
    /// </summary>
    [JsonIgnore]
    public LaunchItem? EditTarget { get; init; }

    [JsonIgnore]
    public bool IsFolder => this.Kind == LaunchItemKind.Folder;

    /// <summary>
    /// Gets what the item opens, which is shown under its name in the search results.
    /// </summary>
    [JsonIgnore]
    public string Description => this.Kind switch
    {
        LaunchItemKind.BuiltInCommand => this.Command?.Description ?? "",
        LaunchItemKind.Folder => "Open folder",
        LaunchItemKind.Script => ScriptArguments.IsUsedBy(this.Script) ? "Script. Press Tab to type arguments." : "Script",
        LaunchItemKind.EditCommand => this.EditTarget?.Kind switch
        {
            null => "Type the name of an item to edit it.",
            LaunchItemKind.Script => "Open the script editor",
            LaunchItemKind.Folder => "Open the folder's properties",
            _ => "Open its properties"
        },
        _ => this.Target
    };

    [JsonIgnore]
    public bool HasCustomIcon => !string.IsNullOrEmpty(this.CustomIcon);

    /// <summary>
    /// Gets the items whose icons are drawn on a folder's tile.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<LaunchItem> PreviewItems => this.Items.Where(x => x.Pinned).Take(PreviewCount).ToList();

    // Reuse the view because it subscribes to the folder's collection until that collection is released.
    [JsonIgnore]
    internal PinnedItemView PinnedItems => _pinnedItems ??= new PinnedItemView(this.Items);

    internal void RefreshPinnedItems()
    {
        _pinnedItems?.Refresh();
        this.OnPropertyChanged(nameof(this.PreviewItems));
    }

    /// <summary>
    /// Gets the item's name and a short description of how it was used.
    /// </summary>
    [JsonIgnore]
    public string Summary
    {
        get
        {
            if (this.IsFolder)
            {
                return $"{this.Name}\n{this.Items.Count} {(this.Items.Count == 1 ? "item" : "items")}";
            }

            return this.LaunchCount == 0
                ? $"{this.Name}\nNot launched yet"
                : $"{this.Name}\nLaunched {this.LaunchCount:N0} {(this.LaunchCount == 1 ? "time" : "times")}, last on {this.LastLaunched?.LocalDateTime:g}";
        }
    }

    /// <summary>
    /// Gets or sets a value that indicates whether the user is dragging this item.
    /// </summary>
    [JsonIgnore]
    public bool IsDragging { get; set => this.SetProperty(ref field, value); }

    /// <summary>
    /// Gets or sets a value that indicates whether dropping now would combine another item with this one.
    /// </summary>
    [JsonIgnore]
    public bool IsDropTarget { get; set => this.SetProperty(ref field, value); }

    /// <summary>
    /// Gets the item's icon. It loads in the background the first time it is read, so it can be <see langword="null"/>.
    /// </summary>
    [JsonIgnore]
    public ImageSource? Icon
    {
        get
        {
            if (this.Command is { } command)
            {
                return _icon ??= IconService.LoadAsset(command.IconFile);
            }

            if (this.Kind == LaunchItemKind.EditCommand)
            {
                return IconService.EditIcon;
            }

            if (!_iconRequested)
            {
                _iconRequested = true;
                this.LoadIcon();
            }

            return _icon;
        }
    }

    /// <summary>
    /// Reads the icon again, for use after the target or the custom icon changed.
    /// </summary>
    public void ReloadIcon()
    {
        // An icon that nothing has asked for yet is read when a tile first shows it.
        if (_iconRequested)
        {
            this.LoadIcon();
        }
    }

    /// <summary>
    /// Reads the icon again, and downloads a website's icon again, for use after something outside the launcher changed.
    /// </summary>
    /// <returns>Whether the icon is now a different picture.</returns>
    public Task<bool> RefreshIconAsync()
    {
        _iconRequested = true;
        return this.LoadIconAsync(true);
    }

    /// <summary>
    /// Records that the item was launched.
    /// </summary>
    public void RecordLaunch(DateTimeOffset when)
    {
        this.LastLaunched = when;
        this.LaunchCount++;
    }

    /// <summary>
    /// Creates a copy whose properties can be edited without changing this item.
    /// </summary>
    public LaunchItem CreateDraft()
    {
        var draft = new LaunchItem { LaunchCount = this.LaunchCount, LastLaunched = this.LastLaunched, DateAdded = this.DateAdded };
        draft.ApplyDraft(this);
        return draft;
    }

    /// <summary>
    /// Copies the properties the user can edit from another item. The script is not one of them, because it has its own
    /// editor, which can be open and save at the same time.
    /// </summary>
    public void ApplyDraft(LaunchItem draft)
    {
        var targetChanged = this.Target != draft.Target || this.IconLocation != draft.IconLocation;
        this.Kind = draft.Kind;
        this.Pinned = draft.Pinned;
        this.Name = draft.Name;
        this.Alias = draft.Alias;
        this.MacroKey = draft.MacroKey;
        this.Target = draft.Target;
        this.Arguments = draft.Arguments;
        this.WorkingDirectory = draft.WorkingDirectory;
        this.WindowState = draft.WindowState;
        this.RunAsAdministrator = draft.RunAsAdministrator;
        this.IconLocation = draft.IconLocation;
        this.CustomIcon = draft.CustomIcon;

        if (targetChanged)
        {
            this.ReloadIcon();
        }
    }

    public override string ToString() => this.Name;

    private async void LoadIcon() => await this.LoadIconAsync(false);

    /// <param name="downloadAgain">Whether to ask a website for its icon even when an earlier one was kept.</param>
    /// <returns>Whether the icon is now a different picture.</returns>
    private async Task<bool> LoadIconAsync(bool downloadAgain)
    {
        // A slow result for an earlier target must not replace a newer one.
        var version = ++_iconVersion;
        var target = this.Target;
        var isChanged = await ShowAsync();
        var usesWebsiteIcon = IconService.IsLinkIcon(_icon)
                              || (downloadAgain && string.IsNullOrEmpty(this.CustomIcon) && string.IsNullOrEmpty(this.IconLocation));

        // Show the general icon while the website is asked for its own.
        // An address that is still being typed must not be contacted.
        if (version == _iconVersion && usesWebsiteIcon && !this.IsTyped && this.Kind == LaunchItemKind.File && WebsiteIcons.IsWebsite(target)
            && await WebsiteIcons.Default.DownloadAsync(target) && version == _iconVersion)
        {
            isChanged |= await ShowAsync();
        }

        return isChanged;

        async Task<bool> ShowAsync()
        {
            var icon = await IconService.GetIconAsync(this.Kind, target, this.IconLocation, this.CustomIcon);
            if (version != _iconVersion || IconService.IsSameImage(_icon, icon))
            {
                return false;
            }

            _icon = icon;
            this.OnPropertyChanged(nameof(this.Icon));
            return true;
        }
    }

    private void Items_OnCollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs? e)
    {
        this.OnPropertyChanged(nameof(this.PreviewItems));
        this.OnPropertyChanged(nameof(this.Summary));
    }
}
