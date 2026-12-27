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
using System.Text.Json;

namespace Launcher.Services;

/// <summary>
/// Reads the commands that Command Director exports to a JSON file.
/// </summary>
internal static class CommandDirectorImport
{
    // The numbers that Command Director saves. Its own internal commands have others and cannot run here.
    private const int Process = 0, Folder = 1, Url = 3, JavaScript = 4;

    /// <summary>
    /// The longest description that is used as a name. Longer ones are sentences that do not fit a tile.
    /// </summary>
    private const int MaxNameLength = 40;

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// Reads a file on a worker thread, because it and the images it names can be on a slow network drive.
    /// </summary>
    /// <exception cref="JsonException">The file is not JSON.</exception>
    /// <exception cref="InvalidDataException">The file has no list of commands.</exception>
    public static Task<IReadOnlyList<ImportedItem>> ReadFileAsync(string path) => Task.Run(() => Read(File.ReadAllText(path)));

    /// <summary>
    /// Converts the commands in an export file, or in a bare list of them. Those that cannot be converted are left out.
    /// </summary>
    internal static IReadOnlyList<ImportedItem> Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var commands = document.RootElement;

        if (commands.ValueKind == JsonValueKind.Object && commands.TryGetProperty("Commands", out var list))
        {
            commands = list;
        }

        if (commands.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("It is not a Command Director export.");
        }

        var items = new List<ImportedItem>();
        foreach (var element in commands.EnumerateArray())
        {
            try
            {
                if (element.Deserialize<Command>(Options) is { } command && Convert(command) is { } item)
                {
                    items.Add(new ImportedItem(item, command.Group?.Trim() ?? ""));
                }
            }
            catch (Exception ex) when (ex is JsonException or ArgumentException)
            {
                Trace.TraceWarning("A command was not imported: {0}", ex.Message);
            }
        }

        return items;
    }

    private static LaunchItem? Convert(Command command)
    {
        var isScript = command.CommandType == JavaScript;
        var text = ReplaceVariables(command.Text, isScript);
        var alias = command.Alias?.Trim() ?? "";
        var description = command.Description?.Trim() ?? "";
        var name = description.Length is > 0 and <= MaxNameLength && !description.Contains('\n') ? description : alias;

        if (name.Length == 0 || string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var item = new LaunchItem
        {
            Name = name,
            Alias = name.Equals(alias, StringComparison.OrdinalIgnoreCase) ? "" : alias,
            LaunchCount = Math.Max(0, command.RunCount),
            LastLaunched = ToDate(command.LastRun),
            DateAdded = ToDate(command.DateAdded) ?? DateTimeOffset.Now,
            CustomIcon = File.Exists(command.ImagePath) ? command.ImagePath : null
        };

        switch (command.CommandType)
        {
            case Process:
                item.Target = text.Trim();
                item.Arguments = ReplaceVariables(command.Arguments);
                item.WorkingDirectory = ReplaceVariables(command.StartupDirectory);
                return item;
            case Folder:
                item.Target = text.Trim();
                return item;
            case Url when ToAddress(text.Trim() + ReplaceVariables(command.Arguments)) is { } address:
                // Command Director puts the arguments at the end of the address.
                item.Target = address;
                return item;
            case JavaScript:
                item.Kind = LaunchItemKind.Script;
                item.Script = text;
                return item;
            default:
                return null;
        }
    }

    private static string? ToAddress(string text) =>
        Uri.TryCreate(text, UriKind.Absolute, out _) ? text : ShortcutReader.FromTypedAddress(text)?.Target;

    /// <summary>
    /// Converts a date. Command Director saves the earliest one there is for a command that never ran.
    /// </summary>
    private static DateTimeOffset? ToDate(DateTime date) => date.Year > 1 ? new DateTimeOffset(date) : null;

    /// <summary>
    /// Replaces Command Director's variables, which the launcher does not have, with their values on this computer.
    /// The variables for the current date and time have no fixed value, so they are kept.
    /// </summary>
    private static string ReplaceVariables(string? text, bool isScript = false)
    {
        return (text ?? "")
            .Replace("@username", Environment.UserName)
            .Replace("@user-domain-name", Environment.UserDomainName)
            .Replace("@machine-name", Environment.MachineName)
            .Replace("@roamingAppData", GetFolder(Environment.SpecialFolder.ApplicationData))
            .Replace("@appData", GetFolder(Environment.SpecialFolder.LocalApplicationData))
            .Replace("@desktop", GetFolder(Environment.SpecialFolder.Desktop))
            .Replace("@favorites", GetFolder(Environment.SpecialFolder.Favorites));

        // Scripts have paths in strings, where a backslash is written twice.
        string GetFolder(Environment.SpecialFolder folder)
        {
            var path = Environment.GetFolderPath(folder);
            return isScript ? path.Replace(@"\", @"\\") : path;
        }
    }

    /// <summary>
    /// The parts of a Command Director command that the launcher has a use for.
    /// </summary>
    private sealed class Command
    {
        public string? Alias { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("Command")]
        public string? Text { get; set; }

        public string? Arguments { get; set; }
        public string? Description { get; set; }
        public string? StartupDirectory { get; set; }
        public int? CommandType { get; set; }
        public DateTime LastRun { get; set; }
        public DateTime DateAdded { get; set; }
        public int RunCount { get; set; }
        public string? Group { get; set; }
        public string? ImagePath { get; set; }
    }
}
