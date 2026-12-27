using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.Win32;
using Voidstrap.Models.Persistable;

namespace Voidstrap.Utility;

internal static class VoidstrapInstallImport
{
    public const string Source = "Voidstrap";

    private const string SettingsFileName = "AppSettings.json";

    private const string ModsFolderName = "VoidstrapMods";

    private static readonly string[] CopiedFolders = ["Themes", "Media"];

    private static readonly HashSet<string> MachineSettings = new(StringComparer.Ordinal)
    {
        nameof(AppSettings.ClientPath),
        nameof(AppSettings.PlayerInstallLocation),
        nameof(AppSettings.VngInstallLocation),
        nameof(AppSettings.StudioInstallLocation),
    };

    public static string? FindSettings()
    {
        foreach (string root in InstallRoots())
        {
            string settings = Path.Combine(root, "Config", SettingsFileName);
            if (File.Exists(settings))
                return settings;
        }
        return null;
    }

    public static string? FindRoot(string settingsPath)
    {
        string? folder = Path.GetDirectoryName(Path.GetFullPath(settingsPath));
        return folder != null && Path.GetFileName(folder).Equals("Config", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(folder) : null;
    }

    public static string FlagsPath(string settingsPath)
    {
        string root = FindRoot(settingsPath) ?? Path.GetDirectoryName(Path.GetFullPath(settingsPath))!;
        return Path.Combine(root, ModsFolderName, "ClientSettings", "ClientAppSettings.json");
    }

    public static JsonObject ReadSettings(JsonObject original, CancellationToken token, out int skipped)
    {
        JsonObject known = JsonSerializer.SerializeToNode(new AppSettings())!.AsObject();
        JsonObject settings = new();
        skipped = 0;
        foreach ((string name, JsonNode? value) in original)
        {
            token.ThrowIfCancellationRequested();
            if (!known.ContainsKey(name) || MachineSettings.Contains(name) || (name == nameof(AppSettings.Theme2) && !IsCustomTheme(value)))
            {
                skipped++;
                continue;
            }
            settings[name] = Rename(value?.DeepClone());
        }
        return settings;
    }

    public static JsonNode? Relocate(JsonNode? node, string sourceRoot)
    {
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(sourceRoot));
        return Rewrite(node?.DeepClone(), text => RelocatePath(text, root));
    }

    public static void CopyFiles(string sourceRoot)
    {
        const string LOG_IDENT = "VoidstrapInstallImport::CopyFiles";
        IEnumerable<(string Source, string Destination)> folders = CopiedFolders
            .Select(folder => (Path.Combine(sourceRoot, folder), Path.Combine(Paths.Base, folder)))
            .Prepend((Path.Combine(sourceRoot, ModsFolderName), Paths.Mods));
        foreach ((string source, string destination) in folders)
        {
            if (!Directory.Exists(source))
                continue;
            bool copied = Paths.CopyMissing(source, destination);
            App.Logger.WriteLine(LOG_IDENT, (copied ? "Copied " : "Copied only a part of ") + Path.GetFileName(source));
        }
        CopyBackground(sourceRoot);
    }

    private static void CopyBackground(string sourceRoot)
    {
        const string LOG_IDENT = "VoidstrapInstallImport::CopyBackground";
        string source = Path.Combine(sourceRoot, "Config", "BackgroundSettings.json");
        try
        {
            if (!File.Exists(source) || File.Exists(Paths.BackgroundSettings))
                return;
            JsonNode? background = JsonNode.Parse(File.ReadAllText(source));
            File.WriteAllText(Paths.BackgroundSettings, Relocate(background, sourceRoot)?.ToJsonString() ?? "{}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            App.Logger.WriteLine(LOG_IDENT, "The window background could not be copied: " + ex.Message);
        }
    }

    private static IEnumerable<string> InstallRoots()
    {
        if (Platform.IsWindows)
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Source);
            if (key?.GetValue("InstallLocation") is string location && !string.IsNullOrWhiteSpace(location))
                yield return location;
        }
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Source);
    }

    private static bool IsCustomTheme(JsonNode? node)
    {
        return node is JsonValue value
            && (
                (value.TryGetValue(out int number) && number == (int)Enums.Theme.Custom)
                || (value.TryGetValue(out string? name) && name == nameof(Enums.Theme.Custom))
            );
    }

    private static JsonNode? Rename(JsonNode? node)
    {
        if (node is not JsonValue value || !value.TryGetValue(out string? text))
            return node;
        return text switch
        {
            Source => JsonValue.Create(App.ProjectName),
            Source + " (Default)" => JsonValue.Create(Integrations.Keystrokes.KeystrokeThemeManager.DefaultThemeName),
            _ => node,
        };
    }

    private static JsonNode? Rewrite(JsonNode? node, Func<string, string> change)
    {
        switch (node)
        {
            case JsonObject container:
                foreach (string name in container.Select(pair => pair.Key).ToArray())
                    container[name] = Rewrite(container[name]?.DeepClone(), change);
                return container;
            case JsonArray items:
                for (int index = 0; index < items.Count; index++)
                    items[index] = Rewrite(items[index]?.DeepClone(), change);
                return items;
            case JsonValue value when value.TryGetValue(out string? text):
                return JsonValue.Create(change(text));
            default:
                return node;
        }
    }

    private static string RelocatePath(string text, string root)
    {
        if (!text.StartsWith(root, Paths.PathComparison) || text.Length <= root.Length || text[root.Length] is not '\\' and not '/')
            return text;
        string relative = text[(root.Length + 1)..];
        string first = relative.Split('\\', '/')[0];
        if (first.Equals(ModsFolderName, StringComparison.OrdinalIgnoreCase))
            return Path.Combine(Paths.Mods, relative[first.Length..].TrimStart('\\', '/'));
        return CopiedFolders.Contains(first, StringComparer.OrdinalIgnoreCase) ? Path.Combine(Paths.Base, relative) : text;
    }
}
