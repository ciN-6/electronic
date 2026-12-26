using System.Text.Json;
using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>An installed mod, as its files say it.</summary>
/// <param name="Name">Its id when the manifest gives none that can be read.</param>
/// <param name="Dependencies">The ids it names.</param>
/// <param name="Refusal">Why it would not load with nothing but what it depends on; null if it would.</param>
public sealed record CatalogMod(
    string Id, string Name, string? Version, bool Shipped, IReadOnlyList<string> Dependencies,
    Message? Refusal = null, string? File = null);

/// <param name="Mod">The mod that gives its class.</param>
/// <param name="Name">Its English text, or null when no mod gives one.</param>
public sealed record CatalogMode(string Id, string Mod, string? Name);

/// <summary>What loading some mods would give.</summary>
/// <param name="Loading">The ids that will load, in load order.</param>
/// <param name="Out">Those that will not, with the reason; null for one not installed.</param>
public sealed record ModSelection(IReadOnlyList<string> Loading, IReadOnlyDictionary<string, Message?> Out);

/// <summary>
/// The installed mods, read without running their code (ADR-0022): their manifests, what their assemblies reference,
/// their <c>modes/</c> and their texts.
/// </summary>
public sealed class ModCatalog
{
    private readonly ModLoaderOptions _options;

    // The one that bears each id.
    private readonly Dictionary<string, CatalogMod> _byId;

    private ModCatalog(ModLoaderOptions options, IReadOnlyList<CatalogMod> mods)
    {
        _options = options;
        _byId = mods.GroupBy(mod => mod.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.MaxBy(mod => mod.Shipped)!, StringComparer.Ordinal);
        Mods = [.. mods.OrderBy(mod => mod.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(mod => mod.Id, StringComparer.Ordinal)];
    }

    /// <summary>Everything installed, sorted by name.</summary>
    public IReadOnlyList<CatalogMod> Mods { get; }

    public static ModCatalog Read(ModLoaderOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var found = ModDiscovery.Find(options);
        AssemblyCheck.Run(found);
        var faults = found.Where(mod => mod.Fault is null && mod.AssemblyFault is null)
            .Select(mod => (Mod: mod, Fault: DataFault(mod)))
            .Where(each => each.Fault is not null)
            .ToDictionary(each => each.Mod, each => each.Fault!);
        return new(options, [.. found.Select(mod =>
        {
            var fault = LoadPlan.Make(WithItsDependencies(mod, found), faults).Refused.GetValueOrDefault(mod);
            return new CatalogMod(
                mod.Id, mod.Name ?? mod.Id, mod.Version, mod.Shipped, [.. mod.Manifest?.Dependencies.Keys ?? []],
                fault?.Reason, fault?.File);
        })]);
    }

    /// <summary>The one that bears this id; null if none is installed.</summary>
    public CatalogMod? Find(string id) => _byId.GetValueOrDefault(id);

    /// <summary>These ids and all they depend on, installed or not: what ticking them ticks.</summary>
    public IReadOnlySet<string> WithDependencies(IEnumerable<string> ids) =>
        Closure(ids, id => _byId.GetValueOrDefault(id)?.Dependencies ?? []);

    /// <summary>These ids and all that depend on them: what unticking them unticks.</summary>
    public IReadOnlySet<string> WithDependents(IEnumerable<string> ids) =>
        Closure(ids, id => _byId.Values.Where(mod => mod.Dependencies.Contains(id)).Select(mod => mod.Id));

    /// <summary>The game modes these mods bring, in load order.</summary>
    public IReadOnlyList<CatalogMode> Modes(IReadOnlySet<string> ids)
    {
        var files = ReadOnly(WithDependencies(ids));
        var english = files.Texts.Texts.GetValueOrDefault("en");
        List<CatalogMode> modes = [];
        foreach (var item in files.Items.Find(HostPoints.GameModes.Id)!.Entries)
        {
            // Merged as the loader does: a null takes out what came before.
            List<DataFile> layers = [];
            foreach (var file in item.Layers.Select(layer => layer.File!))
            {
                if (file.Json.ValueKind == JsonValueKind.Null)
                    layers.Clear();
                else
                    layers.Add(file);
            }

            if (layers.Count > 0 && Merger.Merge(layers).Item.Fields.GetValueOrDefault("class")
                is MergedValue { Value.ValueKind: JsonValueKind.String } made)
            {
                modes.Add(new(item.Id, made.Mod, english?.GetValueOrDefault($"mode.{item.Id}")));
            }
        }

        return modes;
    }

    /// <summary>What loading these mods and their dependencies, and no other, would give.</summary>
    public ModSelection Select(IReadOnlySet<string> ids)
    {
        var asked = WithDependencies(ids);
        var plan = ReadOnly(asked).Plan;
        List<string> loading = [.. plan.Order.Select(mod => mod.Id)];
        return new(loading, asked.Except(loading).ToDictionary(
            id => id,
            id => plan.Refused.Where(pair => pair.Key.Id == id).OrderByDescending(pair => pair.Key.Shipped)
                .Select(pair => pair.Value.Reason).FirstOrDefault(),
            StringComparer.Ordinal));
    }

    // What is refused is told mod by mod, so that two that only clash with each other stay offered.
    private static List<ModCandidate> WithItsDependencies(ModCandidate mod, IReadOnlyList<ModCandidate> found)
    {
        var ids = Closure(
            [mod.Id],
            id => (id == mod.Id ? mod : found.FirstOrDefault(each => each.Id == id))?.Manifest?.Dependencies.Keys ?? []);
        return [.. found.Where(each => ids.Contains(each.Id))];
    }

    private static ItemStore ModeStore()
    {
        var items = new ItemStore();
        items.Open(new PointTable<GameModeData>(HostPoints.GameModes.Id, null, HostRegistration.ModesFolder, null));
        return items;
    }

    private static ModFault? DataFault(ModCandidate mod)
    {
        try
        {
            // The log is the loader's to tell.
            DataFolders.Read(ModeStore(), mod.Id, mod.Folder, []);
            new TextFiles().Read(mod.Id, mod.Folder, []);
            return null;
        }
        catch (ModFault fault)
        {
            return fault;
        }
    }

    // Read again from the disk: the mods left out must weigh on nothing, as when the loader loads these only.
    private Files ReadOnly(IReadOnlySet<string> ids) => Files.Read(_options with { Only = ids });

    private static HashSet<string> Closure(IEnumerable<string> ids, Func<string, IEnumerable<string>> next)
    {
        var all = new HashSet<string>(StringComparer.Ordinal);
        var left = new Stack<string>(ids);
        while (left.TryPop(out var id))
        {
            if (!all.Add(id))
                continue;
            foreach (var other in next(id))
                left.Push(other);
        }

        return all;
    }

    /// <summary>What the loader would read of the mods before running any of their code.</summary>
    private sealed record Files(IReadOnlyList<ModCandidate> Mods, LoadPlan Plan, ItemStore Items, TextFiles Texts)
    {
        public static Files Read(ModLoaderOptions options)
        {
            var mods = ModDiscovery.Find(options);
            AssemblyCheck.Run(mods);
            var failed = new Dictionary<ModCandidate, ModFault>();
            while (true)
            {
                var plan = LoadPlan.Make(mods, failed);
                var items = ModeStore();
                var texts = new TextFiles();
                try
                {
                    foreach (var mod in plan.Order)
                    {
                        // The log is the loader's to tell.
                        DataFolders.Read(items, mod.Id, mod.Folder, []);
                        texts.Read(mod.Id, mod.Folder, []);
                    }

                    return new(mods, plan, items, texts);
                }
                catch (ModFault fault) when (plan.Order.Find(mod => mod.Id == fault.Mod) is { } faulty)
                {
                    failed.Add(faulty, fault);
                }
            }
        }
    }
}
