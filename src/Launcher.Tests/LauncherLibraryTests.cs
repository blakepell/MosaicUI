/*
 * Mosaic UI for WPF
 *
 * @project lead      : Blake Pell
 * @website           : https://www.blakepell.com
 * @website           : https://www.apexgate.net
 * @copyright         : Copyright (c), 2023-2026 All rights reserved.
 * @license           : MIT - https://opensource.org/license/mit/
 */

using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using Launcher.Common;
using Launcher.Models;
using Xunit;

namespace Launcher.Tests;

public class LauncherLibraryTests
{
    private static LaunchItem Item(string name, int launches = 0, string target = "") => new() { Name = name, LaunchCount = launches, Target = target };

    private static LaunchItem Folder(string name, params LaunchItem[] items) => new() { Kind = LaunchItemKind.Folder, Name = name, Items = [.. items] };

    [Fact]
    public void CombineTwoItemsCreatesFolderInPlace()
    {
        LaunchItem a = Item("A"), b = Item("B"), c = Item("C");
        ObservableCollection<LaunchItem> root = [a, b, c];

        var folder = LauncherLibrary.Combine(root, c, a);

        Assert.NotNull(folder);
        Assert.Equal([b, folder], root);
        Assert.Equal([c, a], folder.Items);
    }

    [Fact]
    public void CombineWithFolderAddsToIt()
    {
        LaunchItem a = Item("A"), folder = Folder("F", Item("B"));
        ObservableCollection<LaunchItem> root = [a, folder];

        Assert.Same(folder, LauncherLibrary.Combine(root, folder, a));
        Assert.Equal([folder], root);
        Assert.Same(a, folder.Items[1]);
    }

    [Fact]
    public void FoldersAreNeverNested()
    {
        ObservableCollection<LaunchItem> root = [Folder("F", Item("A")), Folder("G", Item("B"))];

        Assert.Null(LauncherLibrary.Combine(root, root[0], root[1]));
        Assert.Equal(2, root.Count);
    }

    [Fact]
    public void RestoreBringsBackAnEmptiedFolder()
    {
        LaunchItem a = Item("A"), only = Item("Only"), folder = Folder("F", only), b = Item("B");
        ObservableCollection<LaunchItem> root = [a, folder, b];

        var removed = LauncherLibrary.Remove(root, only);
        Assert.Equal([a, b], root);

        LauncherLibrary.Restore(root, removed!);
        Assert.Equal([a, folder, b], root);
        Assert.Equal([only], folder.Items);
    }

    [Fact]
    public void UngroupPutsItemsWhereTheFolderWas()
    {
        LaunchItem a = Item("A"), b = Item("B"), c = Item("C"), d = Item("D");
        ObservableCollection<LaunchItem> root = [a, Folder("F", b, c), d];

        LauncherLibrary.Ungroup(root, root[1]);

        Assert.Equal([a, b, c, d], root);
    }

    [Fact]
    public void MoveOutOfFolderRemovesAnEmptyFolder()
    {
        LaunchItem a = Item("A"), b = Item("B");
        ObservableCollection<LaunchItem> root = [Folder("F", a), b];

        LauncherLibrary.MoveOutOfFolder(root, a);

        Assert.Equal([a, b], root);
    }

    [Fact]
    public void SearchRanksNamesThenUse()
    {
        LaunchItem code = Item("Visual Studio Code"), studio = Item("Visual Studio", 9), paint = Item("Paint"), music = Item("Music Vault");
        LaunchItem[] root = [paint, Folder("Work", code, studio), music];

        Assert.Equal([studio, code], LauncherLibrary.Search(root, "vis"));
        Assert.Equal([code], LauncherLibrary.Search(root, "vsc"));
        Assert.Equal([code], LauncherLibrary.Search(root, "studio co"));
        Assert.Equal([music], LauncherLibrary.Search(root, "vault"));
        Assert.Empty(LauncherLibrary.Search(root, "work"));
        Assert.Empty(LauncherLibrary.Search(root, "  "));
    }

    [Fact]
    public void FilterShowsMatchesWithTheirFolders()
    {
        LaunchItem code = Item("Code"), paint = Item("Paint"), notes = Item("Notes");
        LaunchItem work = Folder("Work", code, paint), other = Folder("Other", Item("Music"));
        LaunchItem[] root = [work, other, notes];

        // The folder does not match, but it holds an item that does.
        Assert.Equivalent(new[] { work, code }, LauncherLibrary.Filter(root, " code ", out var matches), strict: true);
        Assert.Equal([code], matches);

        // Everything in a folder that matches is shown.
        Assert.Equivalent(new[] { work, code, paint }, LauncherLibrary.Filter(root, "work", out matches), strict: true);
        Assert.Equal([work], matches);

        Assert.Empty(LauncherLibrary.Filter(root, "missing", out _)!);
        Assert.Null(LauncherLibrary.Filter(root, "  ", out _));
    }

    [Fact]
    public void SearchFindsAliases()
    {
        LaunchItem code = Item("Visual Studio Code"), editor = Item("Editor Plus", 9), paint = Item("Paint");
        code.Alias = " ed ";
        LaunchItem[] root = [editor, Folder("Work", code), paint];

        // The built-in edit command follows the user's own items.
        Assert.Equal([code, editor], LauncherLibrary.Search(root, "ED").SkipLast(1));
        Assert.Equal([editor, code], LauncherLibrary.Search(root, "e").SkipLast(1));
        Assert.Equal([code], LauncherLibrary.Search(root, "vis"));
        Assert.Null(LauncherLibrary.GetArguments(code, "ed file.txt"));
    }

    [Fact]
    public void EditCommandFindsItemsToEdit()
    {
        var script = new LaunchItem { Kind = LaunchItemKind.Script, Name = "kb", Alias = "know" };
        var longer = new LaunchItem { Name = "kb add", Target = "a.exe", LaunchCount = 5 };
        var folder = new LaunchItem { Kind = LaunchItemKind.Folder, Name = "Work" };
        folder.Items.Add(longer);
        LaunchItem[] root = [script, folder];

        // An exact name comes before one that is used more.
        Assert.Equal([script, longer], LauncherLibrary.Search(root, "edit KB").Select(x => x.EditTarget));
        Assert.Same(script, Assert.Single(LauncherLibrary.Search(root, "Edit know")).EditTarget);
        Assert.Same(folder, Assert.Single(LauncherLibrary.Search(root, "edit work")).EditTarget);
        Assert.Empty(LauncherLibrary.Search(root, "edit missing"));
        Assert.Empty(LauncherLibrary.Search(root, "editkb"));

        // Without a name the command offers itself.
        foreach (var text in new[] { "ed", "edit", "edit " })
        {
            var command = Assert.Single(LauncherLibrary.Search(root, text));
            Assert.Equal(LaunchItemKind.EditCommand, command.Kind);
            Assert.Null(command.EditTarget);
            Assert.Equal("Edit ", LauncherLibrary.Complete(command, text));
        }

        Assert.Equal("Edit kb", LauncherLibrary.Complete(LauncherLibrary.Search(root, "edit k")[0], "edit k")[..7]);
    }

    [Fact]
    public void EditCommandIsAlsoASlashCommand()
    {
        var notes = new LaunchItem { Name = "Notes" };
        LaunchItem[] root = [notes];

        Assert.Equal(["/edit", "/editor", "/run", "/refresh", "/backup", "/settings"], LauncherLibrary.Search(root, "/").Select(x => x.Name));

        foreach (var text in new[] { "/e", "/EDIT", " /edit " })
        {
            // The editor's command also starts with this text, but the edit command is first.
            var command = LauncherLibrary.Search(root, text)[0];
            Assert.Equal((LaunchItemKind.EditCommand, "/edit"), (command.Kind, command.Name));
            Assert.Equal("/edit ", LauncherLibrary.Complete(command, text));
        }

        var edit = Assert.Single(LauncherLibrary.Search(root, "/edit no"));
        Assert.Same(notes, edit.EditTarget);
        Assert.Equal("/edit Notes", edit.Name);
        Assert.Equal("/edit Notes", LauncherLibrary.Complete(edit, "/edit no"));
        Assert.Empty(LauncherLibrary.Search(root, "/editno"));
    }

    [Fact]
    public async Task RefreshFindsIconsThatAppearedLater()
    {
        var folder = Directory.CreateTempSubdirectory("LauncherRefresh").FullName;
        try
        {
            var program = Path.Combine(folder, "late.exe");
            LaunchItem late = Item("Late", 0, program), notepad = Item("Notepad", 0, "notepad.exe");
            LaunchItem[] root = [notepad, Folder("F", late)];

            await LauncherLibrary.RefreshIconsAsync(root);
            Assert.Null(late.Icon);
            var icon = notepad.Icon;
            Assert.NotNull(icon);

            File.Copy(Path.Combine(Environment.SystemDirectory, "notepad.exe"), program);
            Assert.Equal(1, await LauncherLibrary.RefreshIconsAsync(root));
            Assert.NotNull(late.Icon);

            // An icon that is still the same is not replaced.
            Assert.Same(icon, notepad.Icon);
            Assert.Equal(0, await LauncherLibrary.RefreshIconsAsync(root));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void ItemsNamedLikeTheEditCommandComeFirst()
    {
        var own = new LaunchItem { Kind = LaunchItemKind.Script, Name = "edit" };
        var notes = new LaunchItem { Name = "Notes" };
        var exact = new LaunchItem { Name = "Edit notes" };

        Assert.Same(own, LauncherLibrary.Search([own, notes], "edit")[0]);
        Assert.Same(own, LauncherLibrary.Search([own, notes], "edit notes")[0]);
        Assert.Same(exact, LauncherLibrary.Search([notes, exact], "edit notes")[0]);
        Assert.Same(notes, LauncherLibrary.Search([notes, exact], "edit note")[0].EditTarget);
    }

    [Fact]
    public void SearchOnlyItemsStayInSettingsAndSearchButLeaveTilesAndPreviews()
    {
        var hidden = JsonSerializer.Deserialize<LaunchItem>("""{"Name":"Notes"}""")!;
        Assert.True(hidden.Pinned);
        var draft = hidden.CreateDraft();
        draft.Pinned = false;
        Assert.True(hidden.Pinned);
        hidden.ApplyDraft(draft);
        Assert.False(hidden.CreateDraft().Pinned);

        var folder = Folder("Tools", Item("A"), hidden, Item("B"));
        folder.Pinned = false;
        var copy = JsonSerializer.Deserialize<LaunchItem>(JsonSerializer.Serialize(folder))!;
        Assert.Same(copy, Assert.Single(LauncherLibrary.Search([copy], "tools")));
        Assert.Same(copy.Items[1], Assert.Single(LauncherLibrary.Search([copy], "notes")));
        Assert.Equal(["A", "B"], copy.PreviewItems.Select(x => x.Name));

        var view = copy.PinnedItems;
        Assert.Equal(2, view.Count);
        Assert.Equal(2, view.SourceIndex(1));
        Assert.Equal(3, view.SourceIndex(2));
        copy.Items.Move(view.SourceIndex(0), view.SourceIndex(1));
        Assert.Equal(["B", "A"], view.Cast<LaunchItem>().Select(x => x.Name));
        copy.Items[0].Pinned = true;
        copy.RefreshPinnedItems();
        Assert.Equal(3, view.Count);
    }

    [Fact]
    public void RunCommandReusesItsResultAndStaysOutOfTheLibrary()
    {
        ObservableCollection<LaunchItem> root = [];
        var run = Assert.Single(LauncherLibrary.Search(root, "/ru"));
        Assert.Same(run, Assert.Single(LauncherLibrary.Search(root, " /RUN ")));
        Assert.Equal("/run", run.Name);
        Assert.Equal("run-command-48.png", run.Command!.IconFile);
        Assert.False(run.Pinned);
        Assert.Empty(root);
        Assert.Empty(LauncherLibrary.Search(root, "run"));
        Assert.Empty(LauncherLibrary.Search(root, "edit /run"));
        Assert.Empty(LauncherLibrary.Search(root, "/run extra"));
    }

    [Fact]
    public void EditorCommandIsFoundNextToTheEditCommand()
    {
        var editor = Assert.Single(LauncherLibrary.Search([], "/editor"));
        Assert.Equal("/editor", editor.Name);
        Assert.False(editor.Command!.KeepsLauncherOpen);
        Assert.NotNull(editor.Icon);
        Assert.Equal(["/edit", "/editor"], LauncherLibrary.Search([], "/edit").Select(x => x.Name));
    }

    [Theory]
    [InlineData("/b", "/backup")]
    [InlineData("/SETTINGS", "/settings")]
    public void SettingsCommandsAreFoundAndKeepTheLauncherOpen(string query, string name)
    {
        var item = Assert.Single(LauncherLibrary.Search([], query));
        Assert.Equal(name, item.Name);
        Assert.True(item.Command!.KeepsLauncherOpen);
        Assert.NotNull(item.Icon);
    }

    [Fact]
    public void SettingsSurviveJson()
    {
        var item = Item("A", 0, @"C:\a.exe");
        item.Alias = "first";
        item.RecordLaunch(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero));
        var settings = new AppSettings { Animation = LauncherAnimation.Fade, Columns = 99, Items = [Folder("F", item)] };

        var copy = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!;

        Assert.Equal(LauncherAnimation.Fade, copy.Animation);
        Assert.Equal(AppSettings.MaxColumns, copy.Columns);
        var read = Assert.Single(Assert.Single(copy.Items).Items);
        Assert.Equal((1, item.LastLaunched, item.Target), (read.LaunchCount, read.LastLaunched, read.Target));
        Assert.Equal("first", read.Alias);
        Assert.Single(copy.Items[0].PreviewItems);

        // Items saved by earlier versions have no alias.
        Assert.Equal("", JsonSerializer.Deserialize<LaunchItem>("{\"Name\":\"A\"}")!.Alias);
    }

    [Fact]
    public void EditingADraftLeavesTheItemAlone()
    {
        var item = Item("A", 4);
        var draft = item.CreateDraft();
        draft.Name = "B";
        draft.Alias = "bee";
        draft.Arguments = "-x";
        Assert.Equal("A", item.Name);

        item.ApplyDraft(draft);
        Assert.Equal(("B", "bee", "-x", 4), (item.Name, item.Alias, item.Arguments, item.LaunchCount));
    }
}
