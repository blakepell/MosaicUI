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
using Launcher.Models;
using Launcher.Services;
using Xunit;

namespace Launcher.Tests;

public class ImportTests
{
    private static LaunchItem ReadOne(object command) => Assert.Single(CommandDirectorImport.Read(JsonSerializer.Serialize(new[] { command }))).Item;

    [Fact]
    public void AddressKeepsItsUseAndGroup()
    {
        var imported = Assert.Single(CommandDirectorImport.Read("""
            { "Version": 1, "Commands": [ { "Alias": "fem", "Command": "https://fem.example.com/", "Arguments": "?q=1", "Description": "FEM (Production)",
              "CommandType": 3, "LastRun": "2024-11-21T10:31:43.5714193-05:00", "RunCount": 14, "Group": " Work ", "ImagePath": "C:\\missing\\x.png" } ] }
            """));
        var item = imported.Item;

        Assert.Equal("Work", imported.Folder);
        Assert.Equal((LaunchItemKind.File, "FEM (Production)", "fem", "https://fem.example.com/?q=1"), (item.Kind, item.Name, item.Alias, item.Target));
        Assert.Equal(14, item.LaunchCount);
        Assert.Equal(new DateTime(2024, 11, 21, 15, 31, 43), item.LastLaunched!.Value.UtcDateTime, TimeSpan.FromSeconds(1));
        Assert.Null(item.CustomIcon);
    }

    [Fact]
    public void ProgramFolderAndScriptAreConverted()
    {
        var program = ReadOne(new { Alias = "a", Command = @"C:\a.exe", Arguments = "-u @username", StartupDirectory = @"C:\x", CommandType = 0 });
        Assert.Equal((LaunchItemKind.File, @"C:\a.exe", "-u " + Environment.UserName, @"C:\x"), (program.Kind, program.Target, program.Arguments, program.WorkingDirectory));

        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var folder = ReadOne(new { Alias = "f", Command = @"@appData\Temp", CommandType = 1 });
        Assert.Equal((LaunchItemKind.File, appData + @"\Temp"), (folder.Kind, folder.Target));

        var script = ReadOne(new { Alias = "s", Command = "open('@appData');", CommandType = 4 });
        Assert.Equal((LaunchItemKind.Script, $"open('{appData.Replace(@"\", @"\\")}');", ""), (script.Kind, script.Script, script.Target));
    }

    [Fact]
    public void CommandThatNeverRanHasNoDate()
    {
        var item = ReadOne(new { Alias = "a", Command = "a.exe", CommandType = 0, LastRun = "0001-01-01T00:00:00", RunCount = 0 });
        Assert.Null(item.LastLaunched);
        Assert.Equal(0, item.LaunchCount);
    }

    [Fact]
    public void LongDescriptionIsNotTheName()
    {
        var item = ReadOne(new { Alias = "submit", Command = "a.exe", CommandType = 0, Description = new string('x', 80) });
        Assert.Equal(("submit", ""), (item.Name, item.Alias));
    }

    [Fact]
    public void ExistingImageBecomesTheIcon()
    {
        var path = Path.GetTempFileName();
        try
        {
            Assert.Equal(path, ReadOne(new { Alias = "a", Command = "a.exe", CommandType = 0, ImagePath = path }).CustomIcon);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void CommandsWithErrorsAreLeftOut()
    {
        var items = CommandDirectorImport.Read("""
            [ null, 5, {}, { "Alias": "internal", "Command": "x", "CommandType": 5 }, { "Alias": "no type", "Command": "x" },
              { "Alias": "empty", "Command": " ", "CommandType": 0 }, { "Alias": "bad url", "Command": "not an address", "CommandType": 3 },
              { "Alias": "bad date", "Command": "x", "CommandType": 0, "LastRun": "soon" }, { "Alias": "good", "Command": "x", "CommandType": 0, "Group": null } ]
            """);
        Assert.Equal("good", Assert.Single(items).Item.Name);
    }

    [Fact]
    public void OtherFilesAreRejected()
    {
        Assert.Throws<InvalidDataException>(() => CommandDirectorImport.Read("""{ "a": 1 }"""));
        Assert.ThrowsAny<JsonException>(() => CommandDirectorImport.Read("text"));
    }

    [Fact]
    public void ItemsGoInExistingAndNewFolders()
    {
        LaunchItem old = new() { Name = "Old" }, a = new() { Name = "A" }, b = new() { Name = "B" }, c = new() { Name = "C" }, d = new() { Name = "D" };
        var work = new LaunchItem { Kind = LaunchItemKind.Folder, Name = "Work", Items = [old] };
        ObservableCollection<LaunchItem> root = [work];

        LauncherLibrary.Import(root, [new(a, "work"), new(b, ""), new(c, "Home"), new(d, "Home")]);

        Assert.Equal([old, a], work.Items);
        Assert.Equal([work, b], root.Take(2));
        Assert.Equal(("Home", true), (root[2].Name, root[2].IsFolder));
        Assert.Equal([c, d], root[2].Items);
    }

    [Fact]
    public void ScriptsAreComparedBySourceAndRepeatsCanBeKept()
    {
        LaunchItem Script(string source) => new() { Kind = LaunchItemKind.Script, Script = source };
        LaunchItem same = Script("a"), other = Script("b"), again = Script("b");

        Assert.Equal([same], DuplicateFinder.Find([Script("a")], [same, other, again], [], false));
        Assert.Equal([same, again], DuplicateFinder.Find([Script("a")], [same, other, again], []));
    }
}
