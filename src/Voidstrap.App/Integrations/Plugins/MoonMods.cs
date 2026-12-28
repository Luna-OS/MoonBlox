using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Voidstrap.Resources;
using Wpf.Ui.Common;

namespace Voidstrap.Integrations.Plugins;

internal static class MoonMods
{
    private const string Prefix = "MoonMods/";

    internal const string PageId = "main";

    internal sealed record MoonMod(string Name, SymbolRegular Icon, Func<string> ReadTitle, Func<string> ReadDescription)
    {
        private readonly Lazy<JsonObject> _manifest = new(() => ReadManifest(Name));

        public string Title => ReadTitle();

        public string Description => ReadDescription();

        public string Version => _manifest.Value["version"]?.ToString() ?? "0.0.0";

        public IReadOnlyList<string> Network => (_manifest.Value["network"] as JsonArray ?? []).Select(static host => host?.ToString() ?? "").ToList();

        public bool Matches(string text) =>
            new[] { Name, Title, Description }.Any(value => value.Contains(text, StringComparison.CurrentCultureIgnoreCase));
    }

    public static readonly IReadOnlyList<MoonMod> All =
    [
        new("moon-notes", SymbolRegular.Notepad24, () => Strings.Ui_VoidstrapMods_MoonNotesTitle, () => Strings.Ui_VoidstrapMods_MoonNotesDescription),
        new("moon-break", SymbolRegular.DrinkCoffee24, () => Strings.Ui_VoidstrapMods_MoonBreakTitle, () => Strings.Ui_VoidstrapMods_MoonBreakDescription),
        new("moon-robux", SymbolRegular.Calculator24, () => Strings.Ui_VoidstrapMods_MoonRobuxTitle, () => Strings.Ui_VoidstrapMods_MoonRobuxDescription),
    ];

    public static MoonMod? Find(string name) => All.FirstOrDefault(mod => mod.Name == name);

    public static ModLibrary.InstallState GetState(MoonMod mod)
    {
        if (ModLibrary.GetInstalled(mod.Name) is not { } installed)
            return ModLibrary.InstallState.NotInstalled;
        if (installed.OwnerId != 0)
            return ModLibrary.InstallState.NameTaken;
        return Version.TryParse(installed.Version, out Version? local) && Version.TryParse(mod.Version, out Version? shipped) && shipped > local
            ? ModLibrary.InstallState.UpdateAvailable
            : ModLibrary.InstallState.Installed;
    }

    public static void Install(MoonMod mod)
    {
        string staging = Path.Combine(Paths.Temp, "ModImport", Guid.NewGuid().ToString("N"));
        try
        {
            Extract(mod.Name, staging);
            PluginManifest manifest = PluginManifest.Read(staging) ?? throw new InvalidDataException("the file is not a MoonBlox mod, plugin.json is missing");
            ModFiles.Install(new ModFiles.Package(manifest, staging, staging));
        }
        finally
        {
            ModFiles.TryDelete(staging);
        }
        App.Logger.WriteLine("MoonBloxMods", "Installed " + mod.Name + " " + mod.Version + " from MoonBlox");
    }

    internal static void Extract(string name, string folder)
    {
        string root = Prefix + name + "/";
        foreach ((string path, string resource) in ReadFiles())
        {
            if (!path.StartsWith(root, StringComparison.Ordinal))
                continue;
            string target = Path.Combine(folder, path[root.Length..].Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using Stream source = Open(resource);
            using FileStream file = File.Create(target);
            source.CopyTo(file);
        }
    }

    private static JsonObject ReadManifest(string name)
    {
        string path = Prefix + name + "/" + PluginManifest.ManifestFolder + "/plugin.json";
        using Stream source = Open(ReadFiles().First(file => file.Path == path).Resource);
        return JsonSerializer.Deserialize<JsonObject>(source) ?? throw new InvalidDataException(path + " is empty");
    }

    private static IEnumerable<(string Path, string Resource)> ReadFiles() =>
        Assembly
            .GetExecutingAssembly()
            .GetManifestResourceNames()
            .Select(static resource => (Path: resource.Replace('\\', '/'), Resource: resource))
            .Where(static file => file.Path.StartsWith(Prefix, StringComparison.Ordinal));

    private static Stream Open(string resource) =>
        Assembly.GetExecutingAssembly().GetManifestResourceStream(resource) ?? throw new InvalidDataException("Embedded resource could not be opened: " + resource);
}
