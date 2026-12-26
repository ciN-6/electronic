using Electronic.Contract;
using Electronic.Host.Mods;

namespace Electronic.Host;

/// <summary>What one playthrough is made of: the parts its mods bring, and the game mode that rules it.</summary>
public sealed class Playthrough
{
    /// <param name="mode">From now on only the logic thread calls it.</param>
    /// <param name="modeMod">The mod that gave the mode, blamed if it fails; null for the program's.</param>
    /// <param name="partMods">By part id, the mod that gave the class of the part, blamed if it fails.</param>
    /// <param name="partGivers">By part id, every mod that brought or changed the part, in load order.</param>
    public Playthrough(
        IReadOnlyCollection<PartData> parts, IGameMode mode, string? modeMod = null,
        IReadOnlyDictionary<string, string>? partMods = null,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? partGivers = null)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(mode);
        Parts = parts;
        Mode = mode;
        ModeMod = modeMod;
        PartMods = partMods ?? new Dictionary<string, string>();
        PartGivers = partGivers ?? new Dictionary<string, IReadOnlyList<string>>();
    }

    public IReadOnlyCollection<PartData> Parts { get; }

    public IGameMode Mode { get; }

    public string? ModeMod { get; }

    public IReadOnlyDictionary<string, string> PartMods { get; }

    public IReadOnlyDictionary<string, IReadOnlyList<string>> PartGivers { get; }

    /// <summary>
    /// The playthrough of the mods loaded: ruled by their game mode, the first in load order if several (choosing among
    /// them is the menu's), by <see cref="DefaultMode"/> if none.
    /// </summary>
    public static Playthrough From(LoadedMods mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
        var modes = mods.Items(HostPoints.GameModes);
        var items = mods.Items(HostPoints.Parts);
        IReadOnlyCollection<PartData> parts = [.. items.Select(part => part.Item)];
        var partMods = new Dictionary<string, string>(StringComparer.Ordinal);
        var partGivers = items.ToDictionary(
            part => part.Id, part => mods.GiversOf(HostPoints.Parts, part.Id), StringComparer.Ordinal);
        foreach (var part in items)
        {
            // A part with no class is blamed on the mod that gave its package.
            if (mods.GiverOf(HostPoints.Parts, part.Id, part.Item.Part is null ? "package" : "class") is { } mod)
                partMods.Add(part.Id, mod);
        }

        return modes.Count > 0
            ? new(parts, modes[0].Item.Class.Create(), mods.GiverOf(HostPoints.GameModes, modes[0].Id, "class"), partMods, partGivers)
            : new(parts, new DefaultMode(), partMods: partMods, partGivers: partGivers);
    }
}
