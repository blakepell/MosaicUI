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
using Launcher.Common;
using Launcher.Models;
using Xunit;

namespace Launcher.Tests;

/// <summary>
/// Tests when the search results follow the text that the user types.
/// </summary>
public sealed class SearchDelayTests
{
    // The view model takes its settings from here, and they can be registered only once.
    private static readonly AppSettings Settings = new();

    private readonly LaunchItem _notepad = new() { Name = "Notepad", Target = "notepad.exe" };
    private readonly LaunchItem _script = new() { Name = "note", Kind = LaunchItemKind.Script };
    private readonly LauncherViewModel _viewModel;

    static SearchDelayTests() => AppServices.AddSingleton(Settings);

    public SearchDelayTests()
    {
        Settings.Items.Clear();
        Settings.ShowMissingInSearch = false;
        _viewModel = new LauncherViewModel();
        _viewModel.Items.Add(_notepad);
        _viewModel.Items.Add(_script);
    }

    [Fact]
    public void ResultsWaitUntilTheSearchIsFinished()
    {
        _viewModel.SearchText = "notep";
        Assert.False(_viewModel.IsSearching);
        Assert.Empty(_viewModel.Results);

        _viewModel.FinishSearch();
        Assert.True(_viewModel.IsSearching);
        Assert.Equal([_notepad], _viewModel.Results);
    }

    [Fact]
    public void ClearingTheTextEndsTheSearchAtOnce()
    {
        _viewModel.SearchText = "notep";
        _viewModel.FinishSearch();
        _viewModel.SearchText = "note";
        _viewModel.SearchText = "";

        Assert.False(_viewModel.IsSearching);
        Assert.Empty(_viewModel.Results);
        _viewModel.FinishSearch();
        Assert.False(_viewModel.IsSearching);
    }

    [Fact]
    public void TheSameResultsKeepTheirListButAreAnnounced()
    {
        _viewModel.SearchText = "notep";
        _viewModel.FinishSearch();
        var results = _viewModel.Results;
        var announced = 0;
        _viewModel.PropertyChanged += (_, e) => announced += e.PropertyName == nameof(LauncherViewModel.Results) ? 1 : 0;

        _viewModel.SearchText = "notepa";
        _viewModel.FinishSearch();

        Assert.Same(results, _viewModel.Results);
        Assert.Equal(1, announced);
    }

    [Fact]
    public void CompletingAScriptCancelsTheWaitingSearch()
    {
        _viewModel.SearchText = "not";
        _viewModel.FinishSearch();
        var results = _viewModel.Results;
        _viewModel.SearchText = "note";
        _viewModel.CompleteScript(_script);
        _viewModel.FinishSearch();

        Assert.Equal("note ", _viewModel.SearchText);
        Assert.Same(results, _viewModel.Results);
    }

    [Fact]
    public async Task MissingItemsAreFoundOnlyWhenTheSettingIsOn()
    {
        var missing = new LaunchItem { Name = "Notepad old", Target = @"C:\No such directory\notepad.exe" };
        _viewModel.Items.Add(missing);
        Assert.False(new AppSettings().ShowMissingInSearch);

        _viewModel.SearchText = "notep";
        _viewModel.FinishSearch();
        await _viewModel.AvailabilityCheck;
        Assert.Equal([_notepad], _viewModel.Results);

        // The command that edits an item still finds it, and so does the editor.
        _viewModel.SearchText = "edit notepad old";
        _viewModel.FinishSearch();
        Assert.Same(missing, Assert.Single(_viewModel.Results).EditTarget);
        LauncherLibrary.Filter(_viewModel.Items, "notepad old", out var matches);
        Assert.Equal([missing], matches);

        Settings.ShowMissingInSearch = true;
        _viewModel.SearchText = "notep";
        _viewModel.FinishSearch();
        Assert.Equal([_notepad, missing], _viewModel.Results);
    }
}
