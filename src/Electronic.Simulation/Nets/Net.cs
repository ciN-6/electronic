using Electronic.Contract.Electrical;
using Electronic.Simulation.Parts;

namespace Electronic.Simulation.Nets;

/// <summary>How a net is worked out, as the rails stand.</summary>
internal enum NetPath
{
    /// <summary>Held by the supplies of the main island: fixed until the rails change.</summary>
    Fixed,

    /// <summary>A digital net worked out with the others of its word.</summary>
    Word,

    /// <summary>A digital net always worked out on its own.</summary>
    Own,

    /// <summary>A net the solver works out.</summary>
    Solver,
}

/// <summary>One net of the compiled circuit: what is wired on it, and where the rails leave it.</summary>
internal sealed class Net
{
    public required int Index { get; init; }

    /// <summary>For the net of an unconnected pin: its part and pin, which its noise is drawn from.</summary>
    public int PrivatePart, PrivatePin;

    // What is wired, whatever the controls.
    public bool IsRail, IsSolved, HasContact, HasSeveralGrounds;

    /// <summary>The ground net of the chips on it; <see langword="null"/> with no chip pin.</summary>
    public Net? Ground;

    /// <summary>The narrowest window between the thresholds of all the chips on it, for the host.</summary>
    public double LowVolts = Thresholds.Cmos.LowVolts, HighVolts = Thresholds.Cmos.HighVolts;

    /// <summary>The pins of pin groups on it, and those among them that may drive it.</summary>
    public PinState[] Pins = [], Drivers = [];

    public ResistorState[] Resistors = [];

    public required View Host { get; set; }
    public View[] Readers = [];

    /// <summary>Its bit in the memory of levels.</summary>
    public int Bit;

    // Where the rails leave it.
    public int Vertex;

    /// <summary>
    /// The net its noise is drawn from: the one of lowest index among those closed contacts join it to, itself when alone.
    /// </summary>
    public Net Merged = null!;
    public bool IsHeld;
    public int Island = -1;
    public double Potential;
    public NetPath Path;
    public int Group = -1;

    public int Word => Bit >> 6;
    public ulong Mask => 1UL << (Bit & 63);
}

/// <summary>One bit for each net: its level, and whether it has no single level that all its readers agree on.</summary>
internal sealed class NetBits(int words)
{
    public readonly ulong[] Level = new ulong[words];
    public readonly ulong[] Apart = new ulong[words];
}
