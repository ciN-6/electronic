using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;

namespace Electronic.Contract.Testing.Tests;

internal static class TestData
{
    /// <summary>A part whose pins, from 1, are of these kinds.</summary>
    public static ElectricalData Of(params PinKind[] kinds) =>
        new() { Pins = [.. kinds.Select((kind, i) => new PinData(i + 1, kind))] };

    /// <summary>Pins 1 and 2 in, pin 3 out.</summary>
    public static ElectricalData Gate { get; } = Of(PinKind.Input, PinKind.Input, PinKind.Output);

    /// <summary>The same with one control.</summary>
    public static ElectricalData Switched { get; } = Gate with { ControlCount = 1 };
}

/// <summary>A chip written on the spot, for one rule.</summary>
internal sealed class LambdaChip(Action<IPinDeclarations> declare, Probe? wake = null, Probe? powerOn = null) : IChip
{
    public void Declare(IPinDeclarations pins) => declare(pins);

    public void PowerOn(in Pins pins) => powerOn?.Invoke(in pins);

    public void Wake(in Pins pins) => wake?.Invoke(in pins);
}

internal delegate void Probe(in Pins pins);

/// <summary>Inputs on pins 1 and 2, output on pin 3, 18 ns.</summary>
internal sealed class Nand : IChip
{
    public const int DelayNs = 18;

    private PinGroup _inputs, _y;

    public int Wakes { get; private set; }

    public void Declare(IPinDeclarations pins)
    {
        _inputs = pins.Group([1, 2], WakeOn.Change, DelayNs);
        _y = pins.Group([3]);
    }

    public void Wake(in Pins pins)
    {
        Wakes++;
        pins.Write(_y, pins.Read(_inputs) == 0b11 ? 0 : 1);
    }
}

/// <summary>D on pin 1, CLK on pin 2, Q on pin 3.</summary>
internal sealed class FlipFlop : IChip
{
    public const int DelayNs = 10;

    private PinGroup _d, _clk, _q;
    private int _state;

    public void Declare(IPinDeclarations pins)
    {
        _d = pins.Group([1]);
        _clk = pins.Group([2], WakeOn.Rise);
        _q = pins.Group([3]);
    }

    public void PowerOn(in Pins pins) => _state = 0;

    public void Wake(in Pins pins)
    {
        if (pins.Rose(_clk))
            _state = pins.Read(_d);
        pins.Write(_q, _state, DelayNs);
    }
}

/// <summary>A square wave on pin 1, half a period set by <see cref="HalfPeriodNs"/>.</summary>
internal sealed class Divider : IChip
{
    public const int HalfPeriodNs = 100;

    private PinGroup _out;
    private int _level;

    public void Declare(IPinDeclarations pins) => _out = pins.Group([1]);

    public void PowerOn(in Pins pins)
    {
        _level = 0;
        pins.WakeIn(HalfPeriodNs);
    }

    public void Wake(in Pins pins)
    {
        if (pins.TimeIsUp)
        {
            _level ^= 1;
            pins.WakeIn(HalfPeriodNs);
        }
        pins.Write(_out, _level);
    }
}

/// <summary>A port: the values on pins 1 to 4, the direction on pins 5 to 8, the port on pins 9 to 12.</summary>
internal sealed class Port : IChip
{
    private PinGroup _value, _direction, _port;

    public void Declare(IPinDeclarations pins)
    {
        _value = pins.Group([1, 2, 3, 4], WakeOn.Change);
        _direction = pins.Group([5, 6, 7, 8], WakeOn.Change);
        _port = pins.Group([9, 10, 11, 12], WakeOn.Change);
    }

    public void Wake(in Pins pins) => pins.WriteOnly(_port, pins.Read(_value), pins.Read(_direction));

    public static ElectricalData Data { get; } = TestData.Of(
        [.. Enumerable.Repeat(PinKind.Input, 8), .. Enumerable.Repeat(PinKind.Output, 4)]);
}
