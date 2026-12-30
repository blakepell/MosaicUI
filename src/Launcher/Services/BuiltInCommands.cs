/*
 * Mosaic UI for WPF
 *
 * @project lead      : Blake Pell
 * @website           : https://www.blakepell.com
 * @website           : https://www.apexgate.net
 * @copyright         : Copyright (c), 2023-2026 All rights reserved.
 * @license           : MIT - https://opensource.org/license/mit/
 */

using System.Runtime.InteropServices;
using Argus.Memory;

namespace Launcher.Services;

/// <summary>
/// A search-only command. Implementations are shared across searches.
/// </summary>
internal interface IBuiltInCommand
{
    string Name { get; }
    string Description { get; }
    string IconFile { get; }

    /// <summary>
    /// Gets the message to show while the command runs.
    /// </summary>
    string? Progress => null;

    /// <summary>
    /// Gets whether the launcher goes back to the tiles and stays open for the command, instead of closing first.
    /// </summary>
    bool KeepsLauncherOpen => this.Progress is not null;

    /// <summary>
    /// Runs the command.
    /// </summary>
    /// <param name="window">The launcher's window.</param>
    /// <returns>A message about the result, or <see langword="null"/> when there is nothing to tell.</returns>
    Task<string?> ExecuteAsync(MainWindow window);
}

internal static class BuiltInCommands
{
    // Register commands here. Each gets one reusable result and loads its icon only on demand.
    private static readonly LaunchItem[] Results =
    [
        CreateResult(new EditorCommand()),
        CreateResult(new RunCommand()),
        CreateResult(new RefreshCommand()),
        CreateResult(new BackupCommand()),
        CreateResult(new SettingsCommand())
    ];

    private static LaunchItem CreateResult(IBuiltInCommand command) => new()
    {
        Kind = LaunchItemKind.BuiltInCommand,
        Name = command.Name,
        Pinned = false,
        Command = command
    };

    public static void AddMatches(List<LaunchItem> results, string query)
    {
        foreach (var item in Results)
        {
            if (item.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase))
            {
                results.Add(item);
            }
        }
    }
}

/// <summary>
/// Opens the editor for all items, like the button on the launcher.
/// </summary>
internal sealed class EditorCommand : IBuiltInCommand
{
    public string Name => "/editor";
    public string Description => "View and edit all items in one window";
    public string IconFile => "hierarchy-96.png";

    public Task<string?> ExecuteAsync(MainWindow window)
    {
        window.ShowEditor();
        return Task.FromResult<string?>(null);
    }
}

internal sealed class RunCommand : IBuiltInCommand
{
    public string Name => "/run";
    public string Description => "Open the Windows Run dialog";
    public string IconFile => "run-command-48.png";

    public Task<string?> ExecuteAsync(MainWindow window) => ShellThread.RunAsync(string? () =>
    {
        var type = Type.GetTypeFromProgID("Shell.Application") ?? throw new NotSupportedException("The Windows shell is not available.");
        dynamic shell = Activator.CreateInstance(type)!;
        try
        {
            shell.FileRun();
            return null;
        }
        finally
        {
            Marshal.ReleaseComObject(shell);
        }
    });
}

/// <summary>
/// Reads every icon again. A program can be installed after the launcher looked for it, for example when two computers
/// share a settings file.
/// </summary>
internal sealed class RefreshCommand : IBuiltInCommand
{
    public string Name => "/refresh";
    public string Description => "Look for new icons for all items";
    public string IconFile => "refresh2-48.png";
    public string Progress => "Refreshing the icons...";

    public async Task<string?> ExecuteAsync(MainWindow window)
    {
        var changed = await LauncherLibrary.RefreshIconsAsync(AppServices.GetRequiredService<LauncherViewModel>().Items);
        return changed switch
        {
            0 => "All icons are up to date.",
            1 => "Refreshed 1 icon.",
            _ => $"Refreshed {changed:N0} icons."
        };
    }
}

/// <summary>
/// Backs up the settings file, like the button in the settings.
/// </summary>
internal sealed class BackupCommand : IBuiltInCommand
{
    public string Name => "/backup";
    public string Description => "Back up the settings file";
    public string IconFile => "backup-96.png";
    public bool KeepsLauncherOpen => true;

    public Task<string?> ExecuteAsync(MainWindow window)
    {
        // The window shows the result itself.
        window.BackUpSettings();
        return Task.FromResult<string?>(null);
    }
}

/// <summary>
/// Opens the settings, like the button on the launcher.
/// </summary>
internal sealed class SettingsCommand : IBuiltInCommand
{
    public string Name => "/settings";
    public string Description => "Open the launcher's settings";
    public string IconFile => "settings-48.png";
    public bool KeepsLauncherOpen => true;

    public Task<string?> ExecuteAsync(MainWindow window)
    {
        window.ShowSettings();
        return Task.FromResult<string?>(null);
    }
}
