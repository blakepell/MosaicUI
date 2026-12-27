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
    /// Gets the message to show while the command runs. The launcher closes first when there is none.
    /// </summary>
    string? Progress => null;

    /// <summary>
    /// Runs the command.
    /// </summary>
    /// <returns>A message about the result, or <see langword="null"/> when there is nothing to tell.</returns>
    Task<string?> ExecuteAsync();
}

internal static class BuiltInCommands
{
    // Register commands here. Each gets one reusable result and loads its icon only on demand.
    private static readonly LaunchItem[] Results = [CreateResult(new RunCommand()), CreateResult(new RefreshCommand())];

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

internal sealed class RunCommand : IBuiltInCommand
{
    public string Name => "/run";
    public string Description => "Open the Windows Run dialog";
    public string IconFile => "run-command-48.png";

    public Task<string?> ExecuteAsync() => ShellThread.RunAsync(string? () =>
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

    public async Task<string?> ExecuteAsync()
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
