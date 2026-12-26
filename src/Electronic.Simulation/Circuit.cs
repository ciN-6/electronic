using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;

namespace Electronic.Simulation;

/// <summary>
/// What the engine runs: parts and the nets their pins are on. The nets, from 0 to <paramref name="NetCount"/> − 1, are
/// already reduced to bare metal: the engine knows no hole and no wire.
/// </summary>
public sealed record Circuit(int NetCount, IReadOnlyList<CircuitPart> Parts);

/// <summary>One part of a circuit.</summary>
/// <param name="Id">The host's own number for it, unique in the circuit. A part keeps its state while it keeps it.</param>
/// <param name="Data">What it is to the circuit.</param>
/// <param name="Chip">What acts in it, or <see langword="null"/>.</param>
/// <param name="NetOfPin">The net of each pin, by pin number. A pin left out is joined to nothing.</param>
public sealed record CircuitPart(int Id, ElectricalData Data, IChip? Chip, IReadOnlyDictionary<int, int> NetOfPin)
{
    /// <summary>
    /// Where each control of the part is set, by its rank: one value for each of <see cref="ElectricalData.ControlCount"/>,
    /// or none, for all at 0.
    /// </summary>
    public IReadOnlyList<int> Controls { get; init; } = [];

    /// <summary>The ranks of its one-way elements that are burnt already.</summary>
    public IReadOnlyList<int> BurntElements { get; init; } = [];

    /// <summary>The ranks of its supplies that are burnt already.</summary>
    public IReadOnlyList<int> BurntSupplies { get; init; } = [];

    /// <summary>Whether its chip is burnt already.</summary>
    public bool IsChipBurnt { get; init; }
}
