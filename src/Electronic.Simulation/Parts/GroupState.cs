using Electronic.Contract.Chips;
using Electronic.Simulation.Nets;
using Electronic.Simulation.Timing;

namespace Electronic.Simulation.Parts;

/// <summary>One pin group a chip declared: where it is in memory, what it drives and what is on its way.</summary>
internal sealed class GroupState
{
    public GroupState() => Landing = new(EventKind.Write, this);

    /// <summary>When its write on the way lands.</summary>
    public ScheduledEvent Landing { get; }

    public required ChipState Chip { get; init; }
    public required WakeOn Wake { get; init; }
    public required int Delay { get; init; }
    public PinState[] Pins = [];

    /// <summary>The pins that may drive, by bit.</summary>
    public int Outputs;

    // Its place in the memory of levels; straight when its pins are side by side in one word.
    public NetBits Bits = null!;
    public bool Straight;
    public int Word, Shift;
    public ulong Mask;

    /// <summary>What it drives, by bit of the group.</summary>
    public int Value, Driven;

    public int PendingValue, PendingDriven;

    public long LastChange = long.MinValue / 2;
    public long RoseAt, FellAt;

    /// <summary>Its share of what drives each word it has outputs in.</summary>
    public DriverEntry[] Entries = [];

    /// <summary>Drops what it drives.</summary>
    public void Reset()
    {
        Value = Driven = 0;
        RefreshEntries();
    }

    public void RefreshEntries()
    {
        for (var i = 0; i < Entries.Length; i++)
            Entries[i].Refresh();
    }
}

/// <summary>What the outputs of one pin group drive in one word, as the nets that are at 1 and those at 0.</summary>
internal sealed class DriverEntry(GroupState group, PinState[] pins)
{
    public ulong Ones, Zeros;

    public void Refresh()
    {
        ulong ones = 0, zeros = 0;
        for (var i = 0; i < pins.Length; i++)
        {
            var pin = pins[i];
            if ((group.Driven >> pin.Index & 1) == 0) continue;
            if ((group.Value >> pin.Index & 1) != 0) ones |= pin.Net.Mask;
            else zeros |= pin.Net.Mask;
        }
        Ones = ones;
        Zeros = zeros;
    }
}
