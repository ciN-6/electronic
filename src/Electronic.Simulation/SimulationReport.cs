namespace Electronic.Simulation;

/// <summary>What happened that the player should hear of.</summary>
public enum SimulationReportKind
{
    ElementBurnOut,
    ChipBurnOut,
    SupplyBurnOut,
    PartFault,
}

/// <summary>Something that happened at one instant.</summary>
/// <param name="Index">The rank of the element or the supply in its part; 0 for a chip or a fault.</param>
public readonly record struct SimulationReport(SimulationReportKind Kind, int PartId, int Index, long Time);

/// <summary>The chip that threw, which stopped the engine.</summary>
public sealed record PartFault(int PartId, Exception Exception, long Time);
