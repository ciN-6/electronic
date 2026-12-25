using Electronic.Contract.Chips;

namespace Electronic.Simulation.Tests;

internal delegate void ChipAction(in Pins pins);

/// <summary>A chip written in the test that uses it.</summary>
internal sealed class TestChip(Action<IPinDeclarations> declare, ChipAction wake, ChipAction? powerOn = null) : IChip
{
    public int Wakes { get; private set; }
    public int PowerOns { get; private set; }

    public void Declare(IPinDeclarations pins) => declare(pins);

    public void PowerOn(in Pins pins)
    {
        PowerOns++;
        powerOn?.Invoke(pins);
    }

    public void Wake(in Pins pins)
    {
        Wakes++;
        wake(pins);
    }
}

/// <summary>Drives its one output as told, from power-on: pin 1.</summary>
internal sealed class Driver(int value, int after = 1) : IChip
{
    private PinGroup _out;

    public void Declare(IPinDeclarations pins) => _out = pins.Group([1]);

    public void Wake(in Pins pins) => pins.Write(_out, value, after);
}

/// <summary>Drives pin 1 as its control 0 says: 0, 1, or released for 2.</summary>
internal sealed class Lever : IChip
{
    private PinGroup _out;

    public void Declare(IPinDeclarations pins) => _out = pins.Group([1]);

    public void Wake(in Pins pins)
    {
        var position = pins.Control(0);
        if (position == 2) pins.Release(_out);
        else pins.Write(_out, position);
    }
}

/// <summary>An inverter, 1 in and 2 out, with the delay of a gate.</summary>
internal sealed class Inverter(int delay = 0) : IChip
{
    private PinGroup _in, _out;

    public void Declare(IPinDeclarations pins)
    {
        _in = pins.Group([1], WakeOn.Change, delay);
        _out = pins.Group([2]);
    }

    public void Wake(in Pins pins) => pins.Write(_out, pins.Read(_in) ^ 1);
}

/// <summary>A clock on pin 1, high then low for <paramref name="halfPeriod"/> ns each.</summary>
internal sealed class Clock(long halfPeriod) : IChip
{
    private PinGroup _out;
    private int _level;

    public void Declare(IPinDeclarations pins) => _out = pins.Group([1]);

    public void PowerOn(in Pins pins)
    {
        _level = 0;
        pins.Write(_out, 0);
        pins.WakeIn(halfPeriod);
    }

    public void Wake(in Pins pins)
    {
        if (!pins.TimeIsUp) return;
        _level ^= 1;
        pins.Write(_out, _level);
        pins.WakeIn(halfPeriod);
    }
}

/// <summary>Notes what its group reads each time it is woken, with the time. It drives nothing.</summary>
internal sealed class Probe(int width = 1, WakeOn wake = WakeOn.Change, int delay = 0) : IChip
{
    private PinGroup _in;

    public List<(long Time, int Value)> Seen { get; } = [];
    public List<(long Time, bool Rose, bool Fell)> Edges { get; } = [];

    /// <summary>The value read at the last wake.</summary>
    public int Last => Seen[^1].Value;

    public void Declare(IPinDeclarations pins) => _in = pins.Group([.. Enumerable.Range(1, width)], wake, delay);

    public void Wake(in Pins pins)
    {
        Seen.Add((pins.Now, pins.Read(_in)));
        if (wake is WakeOn.Rise or WakeOn.Fall or WakeOn.Edge) Edges.Add((pins.Now, pins.Rose(_in), pins.Fell(_in)));
    }
}
