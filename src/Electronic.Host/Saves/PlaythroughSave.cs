using System.Text.Json;
using Electronic.Host.Builds;

namespace Electronic.Host.Saves;

/// <summary>Everything the file of a playthrough holds (<c>Docs/Spec/v2.md</c>, "Save"), its power off (ADR-0005).</summary>
/// <param name="Program">The version that wrote it, to name it when the file is too new.</param>
/// <param name="Mode">Null for the host's default mode.</param>
/// <param name="Models">A part or wire names its own by its rank here.</param>
/// <param name="States">By mod id, what each mod keeps.</param>
public sealed record PlaythroughSave(
    string Program,
    string Name,
    DateTimeOffset SavedAt,
    SavedMode? Mode,
    IReadOnlyList<SavedMod> Mods,
    IReadOnlyList<SavedModel> Models,
    IReadOnlyList<SavedWorkbench> Workbenches,
    IReadOnlyDictionary<string, SavedState> States)
{
    /// <summary>Where the panels sit; null before the view first kept one.</summary>
    public DesktopLayout? Layout { get; init; }

    /// <summary>The version of the host's part of the file.</summary>
    public const int Format = 1;

    /// <summary>The version of the program running, which a file says it was written by.</summary>
    internal static string ThisProgram { get; } = typeof(PlaythroughSave).Assembly.GetName().Version!.ToString(3);
}

public sealed record SavedMode(string Id, string Mod);

public enum ModUse
{
    Loaded,

    /// <summary>Still asked for, but absent or refused last time.</summary>
    Missing,

    /// <summary>Taken out by the player, with parts or state left in the file.</summary>
    Removed,
}

/// <param name="Name">The one the player reads, to name a mod that is no longer installed.</param>
/// <param name="Version">Of the last time it was loaded.</param>
public sealed record SavedMod(string Id, string Name, string Version, ModUse Use);

/// <summary>A part in use, once for each grade, shape and set of mods.</summary>
/// <param name="Mods">Those that brought or changed it.</param>
public sealed record SavedModel(string Part, string Grade, IReadOnlyList<string> Mods, Shape Shape);

/// <param name="Seed">The last one drawn; null before the first.</param>
/// <param name="NextId">Above every id given: an id is never used twice.</param>
public sealed record SavedWorkbench(
    string Id, ulong? Seed, int NextId, IReadOnlyList<SavedPart> Parts, IReadOnlyList<SavedWire> Wires)
{
    public const string MainId = "main";
}

/// <param name="Model">Its rank in <see cref="PlaythroughSave.Models"/>.</param>
public sealed record SavedPart(int Id, int Model, WorkbenchPoint Position, IReadOnlyList<PlantedPin> Pins)
{
    /// <summary>By the id of the control, where it is set.</summary>
    public IReadOnlyDictionary<string, int> Controls { get; init; } = new Dictionary<string, int>();

    public SavedBurnt Burnt { get; init; } = SavedBurnt.Nothing;
}

/// <summary>What of a part burnt out, by id: ranks may move when its mod changes.</summary>
public sealed record SavedBurnt(IReadOnlyList<string> Elements, IReadOnlyList<string> Supplies, bool Chip)
{
    public static SavedBurnt Nothing { get; } = new([], [], false);

    public bool Any => Chip || Elements.Count > 0 || Supplies.Count > 0;
}

public sealed record SavedWire(int Id, int Model, PlugPoint From, PlugPoint To);

/// <summary>What one mod keeps. The host never reads <paramref name="Data"/>, and writes it back as it was.</summary>
public sealed record SavedState(string Version, JsonElement Data);
