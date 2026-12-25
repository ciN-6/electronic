using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;

namespace Electronic.Simulation.Tests;

/// <summary>The data of the parts the tests wire. Their pins are numbered as the comments say.</summary>
internal static class TestParts
{
    /// <summary>1: plus, 2: minus.</summary>
    public static ElectricalData Supply(double volts) => new()
    {
        Pins = Passive(2),
        Supplies = [new(1, 2, volts)],
    };

    /// <summary>1 and 2.</summary>
    public static ElectricalData Resistor(double ohms) => new()
    {
        Pins = Passive(2),
        Resistors = [new(1, 2, ohms)],
    };

    /// <summary>1: anode, 2: cathode. 2 V and 10 Ω, standing 30 mA.</summary>
    public static ElectricalData Led() => new()
    {
        Pins = Passive(2),
        OneWayElements = [new(1, 2, 2, 10) { MaxAmperes = 0.03, Light = new(0.001, 0.02) }],
    };

    /// <summary>1 and 2, joined while control 0 is 1: a push button or a switch.</summary>
    public static ElectricalData Button() => new()
    {
        Pins = Passive(2),
        ControlCount = 1,
        Contacts = [new(1, 2, control: 0)],
    };

    /// <summary>
    /// A chip fed by pins <paramref name="inputs"/> + <paramref name="outputs"/> + 1 (power) and + 2 (ground): first its
    /// inputs from 1, then its outputs.
    /// </summary>
    public static ElectricalData Chip(int inputs, int outputs, double outputOhms = 50, Thresholds? thresholds = null) => new()
    {
        Pins =
        [
            .. Enumerable.Range(1, inputs).Select(n => new PinData(n, PinKind.Input)),
            .. Enumerable.Range(inputs + 1, outputs).Select(n => new PinData(n, PinKind.Output) { OutputOhms = outputOhms }),
            new(inputs + outputs + 1, PinKind.Power),
            new(inputs + outputs + 2, PinKind.Ground),
        ],
        Power = new(4, 6),
        Thresholds = thresholds ?? Thresholds.Cmos,
    };

    private static PinData[] Passive(int count) => [.. Enumerable.Range(1, count).Select(n => new PinData(n, PinKind.Passive))];
}
