using Electronic.Contract;
using Electronic.Host.Saves;

namespace Electronic.Host.Builds;

/// <summary>
/// What makes a placed part or wire a ghost: the mods no longer know it as it was placed. All of it is kept as read, so
/// that a save writes it back.
/// </summary>
/// <param name="Data">From the saved shape alone: no class, nothing electrical, no control.</param>
public sealed record Ghost(
    PartData Data, SavedModel Model, IReadOnlyDictionary<string, int> Controls, SavedBurnt Burnt)
{
    /// <summary>Those that brought or changed it when it was saved.</summary>
    public IReadOnlyList<string> Mods => Model.Mods;
}

/// <summary>The data of an item of a build: its ghost's, else the one the playthrough knows its part by.</summary>
public static class ItemData
{
    public static PartData Of(this IReadOnlyDictionary<string, PartData> parts, PlacedPart part)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(part);
        return part.Ghost?.Data ?? parts[part.PartId];
    }

    public static PartData Of(this IReadOnlyDictionary<string, PartData> parts, PlacedWire wire)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(wire);
        return wire.Ghost?.Data ?? parts[wire.PartId];
    }
}
