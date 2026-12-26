using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Mods;
using Electronic.Host.Saves;

namespace Electronic.Host;

/// <summary>The playthrough of a save, or why it does not open.</summary>
/// <param name="FailedMod">
/// The mod that threw while it read its state: the mods are then to be loaded again without it, for this reason.
/// </param>
public sealed record PlaythroughStart(Playthrough? Playthrough, Message? Refusal = null, string? FailedMod = null);

/// <summary>What one playthrough is made of: the parts its mods bring, and the game mode that rules it.</summary>
public sealed class Playthrough
{
    /// <summary>A playthrough with no save and no mod: the mode begins here.</summary>
    /// <param name="mode">From now on only the logic thread calls it.</param>
    /// <param name="modeMod">The mod that gave the mode, blamed if it fails; null for the program's.</param>
    /// <param name="partMods">By part id, the mod that gave the class of the part, blamed if it fails.</param>
    /// <param name="partGivers">By part id, every mod that brought or changed the part, in load order.</param>
    public Playthrough(
        IReadOnlyCollection<PartData> parts, IGameMode mode, string? modeMod = null,
        IReadOnlyDictionary<string, string>? partMods = null,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? partGivers = null)
        : this(parts, Begun(mode, modeMod), modeMod, partMods, partGivers)
    {
    }

    private Playthrough(
        IReadOnlyCollection<PartData> parts, PlaythroughHub hub, string? modeMod,
        IReadOnlyDictionary<string, string>? partMods,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? partGivers)
    {
        ArgumentNullException.ThrowIfNull(parts);
        Parts = parts;
        Hub = hub;
        ModeMod = modeMod;
        PartMods = partMods ?? new Dictionary<string, string>();
        PartGivers = partGivers ?? new Dictionary<string, IReadOnlyList<string>>();
    }

    private static PlaythroughHub Begun(IGameMode mode, string? modeMod)
    {
        ArgumentNullException.ThrowIfNull(mode);
        var hub = new PlaythroughHub(mode, null);
        mode.Begin(hub.For(modeMod));
        hub.Started();
        return hub;
    }

    internal PlaythroughHub Hub { get; }

    public IReadOnlyCollection<PartData> Parts { get; }

    public IGameMode Mode => Hub.Mode;

    public string? ModeMod { get; }

    public IReadOnlyDictionary<string, string> PartMods { get; }

    public IReadOnlyDictionary<string, IReadOnlyList<string>> PartGivers { get; }

    /// <summary>What is on the workbench as the logic starts.</summary>
    public BuildState Build { get; private init; } = new(0, [], []);

    /// <summary>Above every id given.</summary>
    public int NextId { get; private init; } = 1;

    /// <summary>Where the panels sit, as the save had it; null before the view first kept one.</summary>
    public DesktopLayout? Layout { get; private init; }

    /// <summary>The last one drawn; null before the first.</summary>
    public ulong? Seed { get; private init; }

    // Null for a playthrough with no file.
    internal SaveCapture? Capture { get; private init; }

    /// <summary>
    /// The playthrough of the mods loaded: ruled by their game mode, the first in load order if several (choosing among
    /// them is the menu's), by <see cref="DefaultMode"/> if none.
    /// </summary>
    public static Playthrough From(LoadedMods mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
        var modes = mods.Items(HostPoints.GameModes);
        var (mode, modeMod) = modes.Count > 0
            ? (modes[0].Item.Class.Create(), mods.GiverOf(HostPoints.GameModes, modes[0].Id, "class"))
            : ((IGameMode)new DefaultMode(), null);

        var hub = new PlaythroughHub(mode, mods);
        mode.Begin(hub.For(modeMod));
        foreach (var item in mods.Items(HostPoints.SavedStates))
            item.Item.Create(hub.For(item.Id));
        if (hub.Clash is { } clash)
            throw clash;
        hub.Started();

        var (parts, partMods, partGivers) = PartsOf(mods);
        return new(parts, hub, modeMod, partMods, partGivers);
    }

    /// <summary>
    /// The playthrough a save holds, its power off: the game mode it names, its build, and the states of the mods, which
    /// read them here, before anything else.
    /// </summary>
    public static PlaythroughStart Start(LoadedMods mods, PlaythroughSave save)
    {
        ArgumentNullException.ThrowIfNull(mods);
        ArgumentNullException.ThrowIfNull(save);

        var (items, partMods, partGivers) = PartsOf(mods);
        var parts = items.ToDictionary(part => part.Id, StringComparer.Ordinal);
        var loaded = mods.Mods.Select(mod => mod.Manifest.Id).ToHashSet(StringComparer.Ordinal);
        var build = RestoredBuild.Of(save, parts, loaded);

        IGameMode mode = new DefaultMode();
        string? modeMod = null;
        GameModeData? data = null;
        if (save.Mode is { } saved)
        {
            var found = mods.Items(HostPoints.GameModes).FirstOrDefault(each => each.Id == saved.Id);
            if (found is null)
                return new(null, SaveMessages.ModeMissing(NameOf(saved.Mod)));

            // The state of a mode is read only by the mod that wrote it.
            modeMod = mods.GiverOf(HostPoints.GameModes, saved.Id, "class")!;
            if (modeMod != saved.Mod)
                return new(null, SaveMessages.ModeOtherMod(NameOf(modeMod)));
            data = found.Item;
        }

        PlaythroughHub hub;
        try
        {
            mode = data?.Class.Create() ?? mode;
            hub = new(mode, mods) { Build = BuildSummaries.Of(build) };
            mode.Begin(hub.For(modeMod));
            if (hub.Clash is { } clash)
                throw clash;
        }
        catch (Exception error)
        {
            return new(null, SaveMessages.ModeNotMade(NameOf(modeMod!), error.GetType().Name, error.Message));
        }

        List<(string, ISavedState)> states = [];
        foreach (var item in mods.Items(HostPoints.SavedStates))
        {
            try
            {
                var state = item.Item.Create(hub.For(item.Id));
                if (state is not null && save.States.TryGetValue(item.Id, out var kept))
                    state.Read(new(kept.Version, kept.Data));
                if (hub.Clash is { } clash)
                    throw clash;
                if (state is not null)
                    states.Add((item.Id, state));
            }
            catch (Exception error)
            {
                return new(null, Unstarted(error), item.Id);
            }
        }

        hub.Started();
        return new(new(items, hub, modeMod, partMods, partGivers)
        {
            Build = build,
            NextId = save.Workbenches[0].NextId,
            Seed = save.Workbenches[0].Seed,
            Layout = save.Layout,
            Capture = new(save, mods, parts, partGivers, states, hub),
        });

        Message Unstarted(Exception error)
        {
            if (hub.Clash is not { } clash)
                return SaveMessages.StateUnread(error.GetType().Name, error.Message);

            var (first, second) = (NameOf(clash.First ?? "host"), NameOf(clash.Second ?? "host"));
            return clash.IsCommand
                ? SaveMessages.CommandTaken(first, second, clash.Type.Name)
                : SaveMessages.StateTypeTaken(first, second, clash.Type.Name);
        }

        string NameOf(string id) => save.Mods.FirstOrDefault(mod => mod.Id == id)?.Name
            ?? mods.Mods.FirstOrDefault(mod => mod.Manifest.Id == id)?.Manifest.Name ?? id;
    }

    private static (IReadOnlyList<PartData> Parts, Dictionary<string, string> PartMods,
        Dictionary<string, IReadOnlyList<string>> PartGivers) PartsOf(LoadedMods mods)
    {
        var items = mods.Items(HostPoints.Parts);
        var partMods = new Dictionary<string, string>(StringComparer.Ordinal);
        var partGivers = items.ToDictionary(
            part => part.Id, part => mods.GiversOf(HostPoints.Parts, part.Id), StringComparer.Ordinal);
        foreach (var part in items)
        {
            // A part with no class is blamed on the mod that gave its package.
            if (mods.GiverOf(HostPoints.Parts, part.Id, part.Item.Part is null ? "package" : "class") is { } mod)
                partMods.Add(part.Id, mod);
        }

        return ([.. items.Select(part => part.Item)], partMods, partGivers);
    }
}
