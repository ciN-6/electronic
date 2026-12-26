using Electronic.Contract;

namespace Electronic.Host.Builds;

/// <summary>A place on a workbench, in thousandths of an inch.</summary>
public sealed record WorkbenchPoint(int X, int Y);

/// <summary>A pin of a part, in a hole of the part that holds it.</summary>
public sealed record PlantedPin(int Pin, int HolderId, string Hole);

/// <summary>What one end of a wire plugs into: a hole of a placed part, or one of its pins.</summary>
/// <param name="Hole">Null for a pin.</param>
/// <param name="Pin">0 for a hole.</param>
public sealed record PlugPoint(int PartId, string? Hole, int Pin)
{
    public static PlugPoint AtHole(int partId, string hole) => new(partId, hole, 0);

    public static PlugPoint AtPin(int partId, int pin) => new(partId, null, pin);
}

/// <param name="Id">Given by the host; wires share the same numbers.</param>
/// <param name="Pins">The pins that are in holes.</param>
public sealed record PlacedPart(
    int Id, string PartId, string Grade, WorkbenchPoint Position, IReadOnlyList<PlantedPin> Pins)
{
    /// <summary>Where each of its controls is set, in the order of its data.</summary>
    public IReadOnlyList<int> Controls { get; init; } = [];

    /// <summary>The ranks of its one-way elements that burnt out.</summary>
    public IReadOnlyList<int> BurntElements { get; init; } = [];

    /// <summary>The ranks of its supplies that burnt out.</summary>
    public IReadOnlyList<int> BurntSupplies { get; init; } = [];

    public bool IsChipBurnt { get; init; }

    /// <summary>Set for a ghost part, whose controls and burnt ids are all in there.</summary>
    public Ghost? Ghost { get; init; }

    /// <summary>Whether anything of it burnt out: the whole part then counts as burnt out.</summary>
    public bool IsBurntOut => IsChipBurnt || BurntElements.Count > 0 || BurntSupplies.Count > 0 || Ghost?.Burnt.Any == true;
}

public sealed record PlacedWire(int Id, string PartId, string Grade, PlugPoint From, PlugPoint To)
{
    /// <summary>Set for a ghost wire.</summary>
    public Ghost? Ghost { get; init; }
}

/// <summary>A build at one moment. It never changes: a change makes another, with a higher version.</summary>
public sealed record BuildState(long Version, IReadOnlyList<PlacedPart> Parts, IReadOnlyList<PlacedWire> Wires)
{
    /// <summary>Whether a part or a wire is a ghost, which keeps the power off.</summary>
    public bool HasGhosts => Parts.Any(part => part.Ghost is not null) || Wires.Any(wire => wire.Ghost is not null);
}

internal static class BuildSummaries
{
    /// <summary>What mods read of a build: its parts and wires, ghosts left out.</summary>
    public static BuildSummary Of(BuildState build) => new(build.Version,
    [
        .. build.Parts.Where(part => part.Ghost is null).Select(part => new BuiltPart(
            part.Id, new(part.PartId, part.Grade), part.IsBurntOut ? CopyCondition.BurntOut : CopyCondition.Intact)),
        .. build.Wires.Where(wire => wire.Ghost is null)
            .Select(wire => new BuiltPart(wire.Id, new(wire.PartId, wire.Grade), CopyCondition.Intact)),
    ]);
}
