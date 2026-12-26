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

namespace Launcher.Services;

/// <summary>
/// A search-only command. Implementations are shared across searches.
/// </summary>
internal interface IBuiltInCommand
{
    string Name { get; }
    string Description { get; }
    string IconFile { get; }
    Task ExecuteAsync();
}

internal static class BuiltInCommands
{
    // Register commands here. Each gets one reusable result and loads its icon only on demand.
    private static readonly LaunchItem[] Results = [CreateResult(new RunCommand())];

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

    public Task ExecuteAsync() => ShellThread.RunAsync(() =>
    {
        var type = Type.GetTypeFromProgID("Shell.Application") ?? throw new NotSupportedException("The Windows shell is not available.");
        dynamic shell = Activator.CreateInstance(type)!;
        try
        {
            shell.FileRun();
            return true;
        }
        finally
        {
            Marshal.ReleaseComObject(shell);
        }
    });
}
