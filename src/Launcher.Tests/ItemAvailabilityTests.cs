/*
 * Mosaic UI for WPF
 *
 * @project lead      : Blake Pell
 * @website           : https://www.blakepell.com
 * @website           : https://www.apexgate.net
 * @copyright         : Copyright (c), 2023-2026 All rights reserved.
 * @license           : MIT - https://opensource.org/license/mit/
 */

using System.IO;
using Launcher.Models;
using Launcher.Services;
using Xunit;

namespace Launcher.Tests;

/// <summary>
/// Tests which items count as missing from this computer.
/// </summary>
public sealed class ItemAvailabilityTests
{
    [Theory]
    [InlineData("notepad.exe")]
    [InlineData("notepad")]
    [InlineData(@"%windir%\notepad.exe")]
    [InlineData(@"""%windir%\System32\cmd.exe""")]
    [InlineData(@"%windir%\System32\cmd")]
    [InlineData(@"%windir%")]
    [InlineData("https://www.example.com/missing")]
    [InlineData("ms-settings:display")]
    [InlineData("shell:Downloads")]
    [InlineData("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}")]
    [InlineData("")]
    public void TargetsThatWindowsCanOpenAreAvailable(string target) =>
        Assert.False(ItemAvailability.IsMissing(LaunchItemKind.File, target, ""));

    [Theory]
    [InlineData(@"C:\No such directory\program.exe")]
    [InlineData(@"%windir%\no-such-program.exe")]
    [InlineData("no-such-program.exe")]
    [InlineData(@"no-such-directory\program.exe")]
    public void TargetsThatDoNotExistAreMissing(string target) =>
        Assert.True(ItemAvailability.IsMissing(LaunchItemKind.File, target, ""));

    [Fact]
    public void RelativeTargetsAreFoundInTheWorkingDirectory()
    {
        Assert.False(ItemAvailability.IsMissing(LaunchItemKind.File, @"drivers\etc\hosts", @"%windir%\System32"));
        Assert.True(ItemAvailability.IsMissing(LaunchItemKind.File, @"drivers\etc\hosts", "%windir%"));
    }

    [Fact]
    public async Task OnlyInstalledAppsAreAvailable()
    {
        var apps = await AppCatalog.GetAppsAsync();
        Assert.Empty(apps.Where(x => ItemAvailability.IsMissing(LaunchItemKind.App, x.Item.Target, "")).Select(x => x.Item.Target));
        Assert.True(ItemAvailability.IsMissing(LaunchItemKind.App, "No.Such.App_8wekyb3d8bbwe!App", ""));
        Assert.True(ItemAvailability.IsMissing(LaunchItemKind.App, "NoSuchDesktopApp", ""));
    }

    [Fact]
    public async Task RefreshingNoticesAFileThatComesAndGoes()
    {
        var path = Path.GetTempFileName();
        var item = new LaunchItem { Name = "File", Target = path };
        var availability = new ItemAvailability();

        try
        {
            Assert.False(await availability.CheckNewAsync([item]));
            File.Delete(path);
            Assert.False(availability.IsMissing(item));
            await availability.RefreshAsync([item]);
            Assert.True(availability.IsMissing(item));

            await File.WriteAllTextAsync(path, "");
            await availability.RefreshAsync([item]);
            Assert.False(availability.IsMissing(item));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
