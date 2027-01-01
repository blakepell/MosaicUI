/*
 * Mosaic UI for WPF
 *
 * @project lead      : Blake Pell
 * @website           : https://www.blakepell.com
 * @website           : https://www.apexgate.net
 * @copyright         : Copyright (c), 2023-2026 All rights reserved.
 * @license           : MIT - https://opensource.org/license/mit/
 */

using System.Security;
using Microsoft.Win32;

namespace Launcher.Services;

/// <summary>
/// Finds what Windows would open for text the user typed, much like the Run dialog: a program, a file, a directory, or an
/// address.
/// </summary>
internal static class TypedCommand
{
    private const string AppPaths = @"Software\Microsoft\Windows\CurrentVersion\App Paths\";

    private static readonly string[] ProgramExtensions = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD")
        .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// Creates an item that opens what the user typed. This can wait for a network drive, so it is not for the UI thread.
    /// </summary>
    /// <returns>The item, or <see langword="null"/> when the text is nothing that Windows can open.</returns>
    public static LaunchItem? Find(string text)
    {
        text = text.Trim();

        // The launcher's own commands start with a slash, or with the name of the edit command.
        if (text.Length == 0 || text[0] == '/' || LauncherLibrary.GetEditQuery(text) is not null)
        {
            return null;
        }

        try
        {
            if (IconService.IsAddress(text))
            {
                return IsRegisteredAddress(text) ? new LaunchItem { IsTyped = true, Pinned = false, Name = text, Target = text } : null;
            }

            foreach (var (target, arguments) in Split(text))
            {
                // Only a program can do something with arguments.
                if (FindTarget(target, out var isPath) is { } path && (arguments.Length == 0 || IsProgram(path)))
                {
                    var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
                    return new LaunchItem
                    {
                        IsTyped = true,
                        Pinned = false,
                        Name = $"{(name.Length == 0 ? path : name)} {arguments}".TrimEnd(),
                        Target = path,
                        Arguments = arguments,

                        // Like the Run dialog, do not start a program such as cmd in the Windows directory.
                        WorkingDirectory = isPath ? "" : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
                    };
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or ArgumentException or NotSupportedException)
        {
            // Text that cannot be looked up is not a command.
        }

        return null;
    }

    /// <summary>
    /// Returns the ways to divide the text into a target and its arguments, the most likely one first.
    /// </summary>
    private static IEnumerable<(string Target, string Arguments)> Split(string text)
    {
        if (text[0] == '"')
        {
            var end = text.IndexOf('"', 1);
            yield return end < 0 ? (text[1..], "") : (text[1..end], text[(end + 1)..].Trim());
            yield break;
        }

        yield return (text, "");

        // A path can contain spaces, so any of them can be the end of it. The name of a program ends at the first one.
        var isPath = Path.IsPathFullyQualified(Environment.ExpandEnvironmentVariables(text));
        for (int i = isPath ? text.Length - 1 : text.IndexOf(' '); i > 0; i = isPath ? text.LastIndexOf(' ', i - 1) : -1)
        {
            if (text[i] == ' ')
            {
                yield return (text[..i].TrimEnd(), text[i..].Trim());
            }
        }
    }

    /// <param name="target">A path, or the name of a program with or without its extension.</param>
    /// <param name="isPath">Whether the target is a path rather than a name.</param>
    /// <returns>The full path of something that exists, or <see langword="null"/>.</returns>
    internal static string? FindTarget(string target, out bool isPath)
    {
        target = Environment.ExpandEnvironmentVariables(target).Trim();

        // Without the separator, Windows takes a drive to mean the current directory on it.
        if (target.Length == 2 && char.IsAsciiLetter(target[0]) && target[1] == ':')
        {
            target += '\\';
        }

        isPath = Path.IsPathFullyQualified(target);
        if (isPath)
        {
            target = Path.GetFullPath(target);
            return Directory.Exists(target) ? target : GetFileNames(target).FirstOrDefault(File.Exists);
        }

        if (target.Length == 0 || target.IndexOfAny(['\\', '/', ':']) >= 0)
        {
            return null;
        }

        var names = GetFileNames(target).Where(Path.HasExtension).ToList();
        return names.Select(IconService.FindOnPath).FirstOrDefault(Path.IsPathFullyQualified)
               ?? names.Select(FindInAppPaths).FirstOrDefault(x => x is not null);
    }

    private static IEnumerable<string> GetFileNames(string name) => ProgramExtensions.Select(x => name + x.ToLowerInvariant()).Prepend(name);

    /// <summary>
    /// Finds a program that is not on the path but registered its name with Windows, as browsers and Office do.
    /// </summary>
    private static string? FindInAppPaths(string name)
    {
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var key = root.OpenSubKey(AppPaths + name);
            if (key?.GetValue(null) is string value && Environment.ExpandEnvironmentVariables(value).Trim().Trim('"') is var path
                && Path.IsPathFullyQualified(path) && File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    private static bool IsProgram(string path) => ProgramExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Returns whether a program opens addresses of this kind, such as <c>https:</c> or <c>ms-settings:</c>.
    /// </summary>
    private static bool IsRegisteredAddress(string address)
    {
        using var key = Registry.ClassesRoot.OpenSubKey(new Uri(address).Scheme);
        return key?.GetValue("URL Protocol") is not null;
    }
}
