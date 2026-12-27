/*
 * Mosaic UI for WPF
 *
 * @project lead      : Blake Pell
 * @website           : https://www.blakepell.com
 * @website           : https://www.apexgate.net
 * @copyright         : Copyright (c), 2023-2026 All rights reserved.
 * @license           : MIT - https://opensource.org/license/mit/
 */

using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Launcher.Models;
using Launcher.Services;
using Xunit;

namespace Launcher.Tests;

public class ServiceTests
{
    [Fact]
    public void KeyboardInputMatchesTheNativeSize()
    {
        // SendInput rejects every event when this is wrong.
        Assert.Equal(IntPtr.Size == 8 ? 40 : 28, Marshal.SizeOf<NativeMethods.Input>());
    }

    [Fact]
    public void InternetShortcutKeepsAddressAndIcon()
    {
        var item = ShortcutReader.FromInternetShortcut(@"C:\Desk\Some Game.url",
            ["[InternetShortcut]", "URL=steam://rungameid/42?a=b", "IconFile=C:\\g.ico", "IconIndex=3"]);

        Assert.Equal(("Some Game", "steam://rungameid/42?a=b", "C:\\g.ico,3"), (item!.Name, item.Target, item.IconLocation));
    }

    [Theory]
    [InlineData("shell32.dll,-16", "shell32.dll", -16)]
    [InlineData(@"C:\a, b\x.ico", @"C:\a, b\x.ico", 0)]
    public void IconLocationIsSplit(string location, string path, int index) => Assert.Equal((path, index), IconService.ParseLocation(location));

    [Theory]
    [InlineData("https://www.example.com/x", "example.com")]
    [InlineData("not an address", null)]
    [InlineData("file:///c:/x", null)]
    public void OnlyWebAddressesAreAccepted(string text, string? name) => Assert.Equal(name, ShortcutReader.FromAddress(text)?.Name);

    [Fact]
    public void StartInfoUsesEveryProperty()
    {
        var item = new LaunchItem
        {
            Target = @"%windir%\System32\notepad.exe", Arguments = "a.txt", WindowState = LaunchWindowState.Maximized
        };
        var info = ItemLauncher.CreateStartInfo(item, true);
        var system = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32");

        Assert.Equal(Path.Combine(system, "notepad.exe"), info.FileName, true);
        Assert.Equal(system, info.WorkingDirectory, true);
        Assert.Equal(("a.txt", "runas", ProcessWindowStyle.Maximized, true), (info.Arguments, info.Verb, info.WindowStyle, info.UseShellExecute));
    }

    [Theory]
    [InlineData("notepad", @"%windir%\System32\notepad.exe", "")]
    [InlineData(" NOTEPAD.EXE ", @"%windir%\System32\notepad.exe", "")]
    [InlineData(@"notepad C:\a b.txt", @"%windir%\System32\notepad.exe", @"C:\a b.txt")]
    [InlineData(@"%windir%\System32", @"%windir%\System32", "")]
    [InlineData(@"%windir%\System32\notepad a.txt b", @"%windir%\System32\notepad.exe", "a.txt b")]
    [InlineData("\"%windir%\\System32\\notepad.exe\" a.txt", @"%windir%\System32\notepad.exe", "a.txt")]
    [InlineData("%SystemDrive%", @"%SystemDrive%\", "")]
    [InlineData("https://example.com/a", "https://example.com/a", "")]
    [InlineData("ms-settings:display", "ms-settings:display", "")]
    public void TypedCommandsAreFound(string text, string target, string arguments)
    {
        var item = TypedCommand.Find(text);

        Assert.NotNull(item);
        Assert.True(item.IsTyped);
        Assert.Equal(Environment.ExpandEnvironmentVariables(target), item.Target, true);
        Assert.Equal(arguments, item.Arguments);
        Assert.NotEmpty(item.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("no-such-program")]
    [InlineData(@"C:\no such directory\file")]
    [InlineData(@"%windir%\System32 extra")]
    [InlineData("milk: buy some")]
    [InlineData("\"")]
    [InlineData("..")]
    [InlineData("/windows")]
    [InlineData("edit notepad")]
    public void OtherTextIsNotACommand(string text) => Assert.Null(TypedCommand.Find(text));

    [Fact]
    public void TypedProgramsStartInTheUsersDirectory()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.Equal(profile, ItemLauncher.CreateStartInfo(TypedCommand.Find("cmd")!, false).WorkingDirectory, true);
    }

    [Fact]
    public async Task ShellSuppliesProgramAndAppIcons()
    {
        Assert.NotNull(await IconService.GetIconAsync(LaunchItemKind.File, "notepad.exe", null, null));
        Assert.NotNull(await IconService.GetIconAsync(LaunchItemKind.File, @"C:\Windows", null, null));

        // A custom icon that no longer exists falls back to the system's.
        Assert.NotNull(await IconService.GetIconAsync(LaunchItemKind.File, "notepad.exe", null, @"C:\missing\icon.png"));

        var apps = await AppCatalog.GetAppsAsync();
        Assert.NotEmpty(apps);
        Assert.NotNull(await IconService.GetIconAsync(apps[0].Item.Kind, apps[0].Item.Target, null, null));
        Assert.All(apps.Where(x => AppCatalog.IsPackaged(x.Item.Target)), x => Assert.True(Path.IsPathFullyQualified(x.Folder!)));
    }

    [Theory]
    [InlineData(96, false, false)]
    [InlineData(40, false, true)]
    [InlineData(70, false, false)]
    [InlineData(70, true, true)]
    public void SmallIconsInALargeSquareAreFound(int artwork, bool hasFrame, bool expected)
    {
        const int size = 96;
        var pixels = new byte[size * size * 4];
        var start = (size - artwork) / 2;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var isArtwork = x >= start && x < start + artwork && y >= start && y < start + artwork;
                var isFrame = hasFrame && (x == 0 || y == 0 || x == size - 1 || y == size - 1);
                pixels[(y * size + x) * 4 + 3] = (byte)(isArtwork ? 255 : isFrame ? 48 : 0);
            }
        }

        Assert.Equal(expected, IconService.IsPadded(BitmapSource.Create(size, size, 96, 96, PixelFormats.Pbgra32, null, pixels, size * 4)));
    }
}
