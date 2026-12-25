using Electronic.Contract;
using Electronic.Host.Mods;

namespace Electronic.Host;

/// <summary>What one playthrough is made of: the parts its mods bring, and the game mode that rules it.</summary>
public sealed class Playthrough
{
    /// <param name="mode">From now on only the logic thread calls it.</param>
    /// <param name="modeMod">The mod that gave the mode, blamed if it fails; null for the program's.</param>
    public Playthrough(IReadOnlyCollection<PartData> parts, IGameMode mode, string? modeMod = null)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(mode);
        Parts = parts;
        Mode = mode;
        ModeMod = modeMod;
    }

    public IReadOnlyCollection<PartData> Parts { get; }

    public IGameMode Mode { get; }

    public string? ModeMod { get; }

    /// <summary>
    /// The playthrough of the mods loaded: ruled by their game mode, the first in load order if several (choosing among
    /// them is the menu's), by <see cref="DefaultMode"/> if none.
    /// </summary>
    public static Playthrough From(LoadedMods mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
        var modes = mods.Items(HostPoints.GameModes);
        IReadOnlyCollection<PartData> parts = [.. mods.Items(HostPoints.Parts).Select(part => part.Item)];
        return modes.Count > 0
            ? new(parts, modes[0].Item.Class.Create(), mods.GiverOf(HostPoints.GameModes, modes[0].Id, "class"))
            : new(parts, new DefaultMode());
    }
}
