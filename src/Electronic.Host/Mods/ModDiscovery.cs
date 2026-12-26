using System.Text.Json;

namespace Electronic.Host.Mods;

/// <summary>
/// Every folder of the two mods folders, those starting with a dot excepted, with its manifest read and its host
/// versions checked.
/// </summary>
internal static class ModDiscovery
{
    public static List<ModCandidate> Find(ModLoaderOptions options)
    {
        var shipped = Folders(options.ShippedFolder, shipped: true, options.Only).ToList();
        var ids = shipped.Select(mod => mod.Id).ToHashSet(StringComparer.Ordinal);
        List<ModCandidate> all = [.. shipped, .. Folders(options.PlayerFolder, shipped: false, options.Only)];
        foreach (var mod in all)
        {
            if (!mod.Shipped && ids.Contains(mod.Id))
                mod.Fault = new(mod.Id, ModMessages.ShippedId(mod.Id), mod.Folder);
            Read(mod, options);
            // A fault of its own says more than the one it is taken out for.
            if (options.Without.TryGetValue(mod.Id, out var reason))
                mod.Fault ??= new(mod.Id, reason);
        }

        return all;
    }

    private static IEnumerable<ModCandidate> Folders(string root, bool shipped, IReadOnlySet<string>? only)
    {
        string[] folders;
        try
        {
            folders = Directory.GetDirectories(Path.GetFullPath(root));
        }
        // An absent or unreadable folder holds no mod.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return [];
        }

        return folders.Order(StringComparer.Ordinal)
            .Where(folder => !Path.GetFileName(folder).StartsWith('.'))
            .Where(folder => only?.Contains(Path.GetFileName(folder)) != false)
            .Select(folder => new ModCandidate(Path.GetFileName(folder), folder, shipped));
    }

    private static void Read(ModCandidate mod, ModLoaderOptions options)
    {
        var file = Path.Combine(mod.Folder, ModManifest.FileName);
        try
        {
            if (!File.Exists(file))
                throw new ModFault(mod.Id, ModMessages.NoManifest(), mod.Folder);

            var root = JsonFiles.Read(mod.Id, file, allowDuplicates: true);
            mod.Name = Peek(root, "name");
            mod.Version = Peek(root, "version");
            var manifest = ManifestReader.Read(mod.Id, file, root);
            mod.Manifest = manifest;
            CheckVersions(manifest, options, file);
        }
        catch (ModFault fault)
        {
            // The first fault stays: a shadowed mod is said to be shadowed, whatever else it has.
            mod.Fault ??= fault;
        }
    }

    private static string? Peek(JsonElement root, string field) =>
        root.ValueKind == JsonValueKind.Object
            && root.EnumerateObject().FirstOrDefault(member => member.NameEquals(field)).Value is var value
            && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static void CheckVersions(ModManifest manifest, ModLoaderOptions options, string file)
    {
        var host = VersionOf(typeof(Contract.IModClass).Assembly);
        if (!host.Accepts(manifest.Host))
            throw new ModFault(manifest.Id, ModMessages.HostVersion(manifest.Host.Text, host.Text), file);

        if (manifest.Panels is not { } asked)
            return;
        if (options.PanelsContract is not { } contract)
            throw new ModFault(manifest.Id, ModMessages.NoPanels(), file);

        var panels = VersionOf(contract);
        if (!panels.Accepts(asked))
            throw new ModFault(manifest.Id, ModMessages.PanelsVersion(asked.Text, panels.Text), file);
    }

    private static ModVersion VersionOf(System.Reflection.Assembly assembly)
    {
        var version = assembly.GetName().Version!;
        return new(version.Major, version.Minor, version.Build, version.ToString(3));
    }
}
