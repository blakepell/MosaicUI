/*
 * Mosaic UI for WPF
 *
 * @project lead      : Blake Pell
 * @website           : https://www.blakepell.com
 * @website           : https://www.apexgate.net
 * @copyright         : Copyright (c), 2023-2026 All rights reserved.
 * @license           : MIT - https://opensource.org/license/mit/
 */

using System.Text.Json;
using Launcher.Common;
using Launcher.Models;
using Xunit;

namespace Launcher.Tests;

public class ItemIdentityTests
{
    private const string Earlier = "2026-01-02T03:04:05+00:00";

    private static LaunchItem Read(string json) => JsonSerializer.Deserialize<LaunchItem>(json)!;

    private static AppSettings ReadSettings(string json) => JsonSerializer.Deserialize<AppSettings>(json)!;

    /// <summary>
    /// Creates an item that was last changed long ago.
    /// </summary>
    private static LaunchItem ReadEarlier() => Read($$"""{"Name":"A","LastUpdated":"{{Earlier}}"}""");

    [Fact]
    public void OlderSettingsReceiveIdsAndDatesThatAreThenKept()
    {
        var settings = ReadSettings($$"""
            {"Items":[{"Name":"A","DateAdded":"{{Earlier}}"},{"Kind":"Folder","Name":"F","DateAdded":"{{Earlier}}","Items":[{"Name":"B","DateAdded":"{{Earlier}}"}]}]}
            """);
        LaunchItem[] items = [settings.Items[0], settings.Items[1], settings.Items[1].Items[0]];

        Assert.True(settings.HasUpgradedItems);
        Assert.Equal(3, items.Select(x => x.Id).Where(x => x != Guid.Empty).Distinct().Count());
        Assert.All(items, x => Assert.Equal(DateTimeOffset.Parse(Earlier), x.LastUpdated));

        var copy = ReadSettings(JsonSerializer.Serialize(settings));
        Assert.False(copy.HasUpgradedItems);
        Assert.Equal(items.Select(x => (x.Id, x.LastUpdated)),
            new[] { copy.Items[0], copy.Items[1], copy.Items[1].Items[0] }.Select(x => (x.Id, x.LastUpdated)));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"\"")]
    [InlineData("\"nonsense\"")]
    [InlineData("{\"a\":[1]}")]
    [InlineData("\"00000000-0000-0000-0000-000000000000\"")]
    public void UnusableIdIsReplaced(string id)
    {
        var item = Read($$"""{"Id":{{id}},"Name":"A"}""");
        Assert.NotEqual(Guid.Empty, item.Id);
        Assert.Equal("A", item.Name);
        Assert.True(item.IsUpgraded);
    }

    [Fact]
    public void RepeatedIdStaysWithTheFirstItem()
    {
        var id = Guid.NewGuid();
        var settings = ReadSettings($$"""{"Items":[{"Id":"{{id}}"},{"Kind":"Folder","Items":[{"Id":"{{id}}"}]}]}""");
        Assert.Equal(id, settings.Items[0].Id);
        Assert.NotEqual(id, settings.Items[1].Items[0].Id);
        Assert.True(settings.HasUpgradedItems);
    }

    [Fact]
    public void ChangingAnItemUpdatesItsDateButNotItsId()
    {
        Action<LaunchItem>[] changes =
        [
            x => x.Name = "B", x => x.Alias = "b", x => x.Pinned = false, x => x.Kind = LaunchItemKind.Script, x => x.Script = "1;",
            x => x.Target = "b.exe", x => x.Arguments = "-b", x => x.WorkingDirectory = @"C:\", x => x.RunAsAdministrator = true,
            x => x.WindowState = LaunchWindowState.Maximized, x => x.IconLocation = "b.ico", x => x.CustomIcon = "b.png",
            x => x.MacroKey = HotKey.Default, x => x.Items.Add(new LaunchItem())
        ];

        foreach (var change in changes)
        {
            var item = ReadEarlier();
            var (id, start) = (item.Id, DateTimeOffset.Now);
            change(item);
            Assert.True(item.LastUpdated >= start);
            Assert.Equal(id, item.Id);
        }
    }

    [Fact]
    public void LaunchingOrSavingWithoutChangesKeepsTheDate()
    {
        var item = ReadEarlier();
        item.RecordLaunch(DateTimeOffset.Now);
        item.IsDragging = true;
        item.ApplyDraft(item.CreateDraft());
        Assert.Equal(DateTimeOffset.Parse(Earlier), item.LastUpdated);
    }

    [Fact]
    public void DraftHasTheSameIdAndDate()
    {
        var item = ReadEarlier();
        var draft = item.CreateDraft();
        Assert.Equal((item.Id, item.LastUpdated), (draft.Id, draft.LastUpdated));
    }
}
