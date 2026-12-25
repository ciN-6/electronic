using Electronic.Simulation.Nets;

namespace Electronic.Simulation.Parts;

/// <summary>One pin of a pin group.</summary>
internal sealed class PinState
{
    public required GroupState Group { get; init; }

    /// <summary>Its rank in the group: its bit.</summary>
    public required int Index { get; init; }

    public required int Number { get; init; }
    public required bool IsOutput { get; init; }
    public required double OutputConductance { get; init; }

    public Net Net = null!;
    public View View = null!;

    /// <summary>The last defined level it had, −1 for none: an edge is measured from it (ADR-0018).</summary>
    public int LastDefined = -1;

    /// <summary>What it read before the change being worked out.</summary>
    public int Had = View.Undefined;
}
