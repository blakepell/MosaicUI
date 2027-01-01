/*
 * Mosaic UI for WPF
 *
 * @project lead      : Blake Pell
 * @website           : https://www.blakepell.com
 * @website           : https://www.apexgate.net
 * @copyright         : Copyright (c), 2023-2026 All rights reserved.
 * @license           : MIT - https://opensource.org/license/mit/
 */

using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Security;

namespace Launcher.Services;

/// <summary>
/// Remembers which items open something that is not on this computer. Looking for it can wait for a network drive, so that
/// happens in the background, and an item counts as available until it is known to be missing.
/// </summary>
internal sealed class ItemAvailability
{
    private readonly record struct Key(LaunchItemKind Kind, string Target, string WorkingDirectory);

    // The value is null while the first check of a target runs.
    private readonly ConcurrentDictionary<Key, bool?> _missing = new();
    private Task _refresh = Task.CompletedTask;

    /// <summary>
    /// Returns whether the last check found nothing for the item to open.
    /// </summary>
    public bool IsMissing(LaunchItem item) => _missing.TryGetValue(GetKey(item), out var isMissing) && isMissing == true;

    /// <summary>
    /// Checks the items that were not checked before.
    /// </summary>
    /// <returns>Whether any of them is missing.</returns>
    public Task<bool> CheckNewAsync(IEnumerable<LaunchItem> items) =>
        this.CheckAsync(GetKeys(items).Where(x => _missing.TryAdd(x, null)).ToList());

    /// <summary>
    /// Checks all items again, because programs and drives come and go. This does nothing while an earlier call still runs.
    /// </summary>
    public Task RefreshAsync(IEnumerable<LaunchItem> items) =>
        _refresh.IsCompleted ? _refresh = this.CheckAsync(GetKeys(items).ToList()) : _refresh;

    private async Task<bool> CheckAsync(IReadOnlyList<Key> keys)
    {
        // A drive that does not answer must not hold up the others.
        var groups = keys.GroupBy(x => x.Kind == LaunchItemKind.App ? "" : Path.GetPathRoot(Expand(x.Target)), StringComparer.OrdinalIgnoreCase);
        var results = await Task.WhenAll(groups.Select(group => Task.Run(() =>
        {
            var anyMissing = false;
            foreach (var key in group)
            {
                var isMissing = IsMissing(key.Kind, key.Target, key.WorkingDirectory);
                _missing[key] = isMissing;
                anyMissing |= isMissing;
            }

            return anyMissing;
        })));
        return results.Contains(true);
    }

    /// <summary>
    /// Looks for what an item opens. This can wait for a network drive, so it is not for the UI thread.
    /// </summary>
    internal static bool IsMissing(LaunchItemKind kind, string target, string workingDirectory)
    {
        target = Expand(target);
        if (target.Length == 0)
        {
            return false;
        }

        try
        {
            return kind switch
            {
                LaunchItemKind.App => !NativeMethods.ShellItemExists(@"shell:AppsFolder\" + target),

                // Windows resolves addresses and its own objects, such as "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}".
                LaunchItemKind.File when !IconService.IsAddress(target) && !target.StartsWith("::", StringComparison.Ordinal) =>
                    TypedCommand.FindTarget(target, out var isPath) is null && (isPath || !ExistsIn(Expand(workingDirectory), target)),
                _ => false
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or ArgumentException
                                       or NotSupportedException or COMException)
        {
            // Nothing is known about it, so do not hide it.
            return false;
        }
    }

    private static bool ExistsIn(string directory, string target)
    {
        directory = Path.IsPathFullyQualified(directory) ? directory : Environment.CurrentDirectory;
        return TypedCommand.FindTarget(Path.GetFullPath(target, directory), out _) is not null;
    }

    private static string Expand(string path) => Environment.ExpandEnvironmentVariables(path).Trim().Trim('"');

    private static IEnumerable<Key> GetKeys(IEnumerable<LaunchItem> items) =>
        items.Where(x => x.Kind is LaunchItemKind.File or LaunchItemKind.App).Select(GetKey).Distinct();

    private static Key GetKey(LaunchItem item) => new(item.Kind, item.Target, item.WorkingDirectory);
}
