/*
 * Mosaic UI for WPF
 *
 * @project lead      : Blake Pell
 * @website           : https://www.blakepell.com
 * @website           : https://www.apexgate.net
 * @copyright         : Copyright (c), 2023-2026 All rights reserved.
 * @license           : MIT - https://opensource.org/license/mit/
 */

using Argus.Memory;

namespace Launcher.Common;

/// <summary>
/// Holds the launcher's state while it runs. Anything that must outlive the process is in <see cref="AppSettings"/>.
/// </summary>
public sealed class LauncherViewModel : ObservableObject
{
    /// <summary>
    /// How long typing has to pause before the results change. Drawing them takes longer than drawing the typed text, which
    /// would otherwise wait for them.
    /// </summary>
    private static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(150);

    private readonly ItemAvailability _availability = new();
    private DispatcherTimer? _searchTimer;
    private LaunchItem? _completedScript;
    private bool _isCompleting;

    public AppSettings Settings { get; } = AppServices.GetRequiredService<AppSettings>();

    public ObservableCollection<LaunchItem> Items => this.Settings.Items;

    public PinnedItemView PinnedItems => field ??= new PinnedItemView(this.Items);

    public string SearchText
    {
        get;
        set
        {
            if (this.SetProperty(ref field, value))
            {
                // Completing a name keeps the results, so the user can still move to another one.
                if (!_isCompleting)
                {
                    this.ScheduleSearch();
                }

                this.UpdateArgumentItem();
            }
        }
    } = "";

    public bool IsSearching { get; private set => this.SetProperty(ref field, value); }

    /// <summary>
    /// Gets the items that match <see cref="SearchText"/>, best match first. While the user types they can be the ones for
    /// an earlier text, until <see cref="FinishSearch"/> is called or typing pauses.
    /// </summary>
    public IReadOnlyList<LaunchItem> Results { get; private set => this.SetProperty(ref field, value); } = [];

    /// <summary>
    /// Gets the search for something that Windows can open, which runs when no item matches. It ends after
    /// <see cref="Results"/> has what it found.
    /// </summary>
    public Task TypedCommandSearch { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Gets the check for <see cref="Results"/> that were never looked for on this computer. It ends after the missing ones
    /// are removed.
    /// </summary>
    internal Task AvailabilityCheck { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Gets or sets the search result that is selected.
    /// </summary>
    public LaunchItem? SelectedResult
    {
        get;
        set
        {
            if (this.SetProperty(ref field, value))
            {
                this.UpdateArgumentItem();
            }
        }
    }

    /// <summary>
    /// Gets the selected script or edit command when <see cref="SearchText"/> is its name or alias and a space, so that
    /// the user is typing what it needs. The search box shows its icon.
    /// </summary>
    public LaunchItem? ArgumentItem { get; private set => this.SetProperty(ref field, value); }

    /// <summary>
    /// Gets or sets a value that indicates whether the launcher stays open when it loses focus. This lasts until it closes.
    /// </summary>
    public bool IsPinned { get; set => this.SetProperty(ref field, value); }

    /// <summary>
    /// Gets or sets the folder that is open, if any.
    /// </summary>
    public LaunchItem? OpenFolder { get; set => this.SetProperty(ref field, value); }

    private void ScheduleSearch()
    {
        // Clearing the text goes back to the tiles at once.
        if (string.IsNullOrWhiteSpace(this.SearchText))
        {
            this.UpdateResults();
            return;
        }

        if (_searchTimer is null)
        {
            _searchTimer = new DispatcherTimer { Interval = SearchDelay };
            _searchTimer.Tick += (_, _) => this.UpdateResults();
        }

        _searchTimer.Stop();
        _searchTimer.Start();
    }

    /// <summary>
    /// Updates the results now if they are still waiting for a pause in typing, for use before acting on them.
    /// </summary>
    public void FinishSearch()
    {
        if (_searchTimer is { IsEnabled: true })
        {
            this.UpdateResults();
        }
    }

    public void UpdateResults()
    {
        _searchTimer?.Stop();
        this.IsSearching = !string.IsNullOrWhiteSpace(this.SearchText);
        var matches = LauncherLibrary.Search(this.Items, this.SearchText, out var scripts);
        var results = this.Settings.ShowMissingInSearch ? matches : matches.Where(x => !_availability.IsMissing(x)).ToList();
        this.AvailabilityCheck = this.Settings.ShowMissingInSearch ? Task.CompletedTask : this.CheckNewMatchesAsync(matches);

        // Once the user chose a script, what follows its name can only be its arguments.
        if (_completedScript is not null && scripts.Contains(_completedScript))
        {
            this.Results = [_completedScript];
            return;
        }

        _completedScript = null;
        if (results.SequenceEqual(this.Results))
        {
            // Keep the list, so its rows are not created again, but still select the best match.
            this.OnPropertyChanged(nameof(this.Results));
        }
        else
        {
            this.Results = results;
        }

        this.TypedCommandSearch = this.IsSearching && results.Count == 0 ? this.FindTypedCommandAsync(this.SearchText) : Task.CompletedTask;
    }

    /// <summary>
    /// Looks again for what every item opens, so that searches can leave out the ones that are missing.
    /// </summary>
    public async Task RefreshAvailabilityAsync()
    {
        if (!this.Settings.ShowMissingInSearch)
        {
            await _availability.RefreshAsync(this.Items.SelectMany(x => x.Items.Prepend(x)));
            this.RemoveMissingResults();
        }
    }

    private async Task CheckNewMatchesAsync(IReadOnlyList<LaunchItem> matches)
    {
        if (await _availability.CheckNewAsync(matches))
        {
            this.RemoveMissingResults();
        }
    }

    private void RemoveMissingResults()
    {
        // A search that still waits for a pause in typing leaves them out itself.
        if (!this.Settings.ShowMissingInSearch && _searchTimer is not { IsEnabled: true } && this.Results.Any(_availability.IsMissing))
        {
            this.UpdateResults();
        }
    }

    private async Task FindTypedCommandAsync(string text)
    {
        var item = await Task.Run(() => TypedCommand.Find(text));

        // The user can have typed more in the meantime.
        if (item is not null && text == this.SearchText && this.Results.Count == 0)
        {
            this.Results = [item];
        }
    }

    /// <summary>
    /// Replaces the search text with a script's name or alias and a space, which are followed by any arguments that were already
    /// typed for it. An edit command is completed with the name of the item it edits.
    /// </summary>
    public void CompleteScript(LaunchItem script)
    {
        _searchTimer?.Stop();
        _completedScript = script;

        // An edit command without an item has to look for one.
        _isCompleting = script.Kind != LaunchItemKind.EditCommand || script.EditTarget is not null;
        this.SearchText = LauncherLibrary.Complete(script, this.SearchText);
        _isCompleting = false;
        this.FinishSearch();
    }

    /// <summary>
    /// Returns what was typed after a script's name or alias, or an empty string when the search text is neither.
    /// </summary>
    public string GetArguments(LaunchItem script) => LauncherLibrary.GetArguments(script, this.SearchText) ?? "";

    private void UpdateArgumentItem()
    {
        var arguments = this.SelectedResult switch
        {
            null => null,
            { Kind: LaunchItemKind.EditCommand } => LauncherLibrary.GetEditQuery(this.SearchText),
            var item => LauncherLibrary.GetArguments(item, this.SearchText)
        };
        this.ArgumentItem = arguments is null ? null : this.SelectedResult;
    }
}
