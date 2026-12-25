using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;
using Electronic.Simulation.Nets;
using Electronic.Simulation.Timing;

namespace Electronic.Simulation.Parts;

/// <summary>A part in the run: what it keeps as long as it stays in place.</summary>
internal sealed class PartState
{
    public PartState(int id, ElectricalData data, IChip? chip, Timeline time, ulong seed)
    {
        Id = id;
        Data = data;
        Source = chip;
        Chip = chip is null ? null : new ChipState(this, chip, time, seed);
        Resistors = [.. data.Resistors.Select(resistor => new ResistorState(resistor))];
        Elements = [.. data.OneWayElements.Select((element, rank) => new ElementState(this, rank, element))];
        Contacts = [.. data.Contacts.Select(contact => new ContactState(this, contact))];
        Supplies = [.. data.Supplies.Select((supply, rank) => new SupplyState(this, rank, supply))];
    }

    public int Id { get; }
    public ElectricalData Data { get; }
    public IChip? Source { get; }
    public ChipState? Chip { get; }
    public int[] Controls = [];

    /// <summary>The net of each pin, by its rank in the data; <see langword="null"/> for one joined to nothing.</summary>
    public Net?[] PinNets = [];
    public ResistorState[] Resistors { get; }
    public ElementState[] Elements { get; }
    public ContactState[] Contacts { get; }
    public SupplyState[] Supplies { get; }
}

/// <summary>How a resistance is taken into account, as the rails stand.</summary>
internal enum ResistorRole
{
    /// <summary>A leg joined to nothing, or on the terminal of a supply that holds nothing.</summary>
    Open,

    /// <summary>It pulls a digital net towards a rail.</summary>
    Pull,

    Solved,
}

internal sealed class ResistorState(ResistorData data)
{
    public readonly double Conductance = 1 / data.Ohms;
    public ResistorData Data => data;
    public Net? First, Second;
    public ResistorRole Role;

    /// <summary>From its first pin to its second, when the solver works it out.</summary>
    public double Current;

    public Net Other(Net net) => ReferenceEquals(net, First) ? Second! : First!;
}

internal sealed class ElementState(PartState part, int rank, OneWayElementData data)
{
    public PartState Part => part;
    public int Rank => rank;
    public OneWayElementData Data => data;
    public readonly double Conductance = 1 / data.Ohms;
    public readonly ElementOverload? Overload = data.MaxAmperes is { } amperes ? new(amperes) : null;
    public Net? Anode, Cathode;
    public bool IsBurnt, IsOpen;

    /// <summary>Its solver group, −1 when open.</summary>
    public int Group = -1;

    /// <summary>Its regime in the last solution, which the next one starts from.</summary>
    public bool IsOn;

    public double Current;
    public double Brightness;
    private double _brightnessSum;
    private long _brightnessSince;

    public void Follow(double amperes, long now)
    {
        Current = amperes;
        Overload?.Follow(amperes, now);
        var brightness = data.Light?.BrightnessAt(amperes) ?? 0;
        if (brightness == Brightness) return;
        _brightnessSum = BrightnessSumAt(now);
        _brightnessSince = now;
        Brightness = brightness;
    }

    public double BrightnessSumAt(long now) => _brightnessSum + Brightness * (now - _brightnessSince);

    public void Burn(long now)
    {
        IsBurnt = true;
        IsOn = false;
        Follow(0, now);
        Overload?.Fill();
    }
}

internal sealed class ContactState(PartState part, ContactData data)
{
    public Net? First, Second;

    public bool IsClosed => part.Controls[data.Control] == data.ClosedAt;
}

internal sealed class SupplyState(PartState part, int rank, SupplyData data)
{
    public PartState Part => part;
    public int Rank => rank;
    public double Volts => data.Volts;
    public SupplyData Data => data;
    public Net Plus = null!, Minus = null!;
    public bool IsBurnt, IsShorted;
    public readonly FaultClock Overload = new();
}
