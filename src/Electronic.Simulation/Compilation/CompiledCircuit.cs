using Electronic.Simulation.Nets;
using Electronic.Simulation.Parts;

namespace Electronic.Simulation.Compilation;

/// <summary>The circuit as the loop walks it: flat arrays, everything made at compilation.</summary>
internal sealed class CompiledCircuit
{
    /// <summary>The nets the host knows: the first ones.</summary>
    public required int HostNets { get; init; }

    public required Net[] Nets { get; init; }
    public required PartState[] Parts { get; init; }
    public required Dictionary<int, PartState> PartsById { get; init; }
    public required ChipState[] Chips { get; init; }
    public required GroupState[] Groups { get; init; }
    public required ResistorState[] Resistors { get; init; }
    public required ElementState[] Elements { get; init; }
    public required ContactState[] Contacts { get; init; }
    public required SupplyState[] Supplies { get; init; }
    public required NetBits Bits { get; init; }

    /// <summary>What drives each word.</summary>
    public required DriverEntry[][] WordDrivers { get; init; }

    /// <summary>The net of each bit, <see langword="null"/> where there is none.</summary>
    public required Net?[] NetOfBit { get; init; }
}
