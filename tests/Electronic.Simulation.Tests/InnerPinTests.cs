using Electronic.Contract.Electrical;

namespace Electronic.Simulation.Tests;

/// <summary>A pin two elements of one part meet on carries the current from one to the other, wired or not.</summary>
public sealed class InnerPinTests
{
    private const double Exact = 1e-9;

    private static PinData[] Passive(int count) => [.. Enumerable.Range(1, count).Select(n => new PinData(n, PinKind.Passive))];

    [Fact]
    public void A_potentiometer_with_an_unwired_wiper()
    {
        var rig = new Rig();
        var id = rig.Add(new ElectricalData { Pins = Passive(3), Resistors = [new(1, 2, 1000), new(2, 3, 4000)] },
            null, rig.Vcc, -1, rig.Gnd);

        var engine = rig.Load();

        Assert.Equal(0.001, engine.ResistorCurrent(id, 0), Exact);
        Assert.Equal(0.001, engine.ResistorCurrent(id, 1), Exact);
    }

    [Fact]
    public void A_resistor_and_an_LED_in_one_part()
    {
        var rig = new Rig();
        var id = rig.Add(
            new ElectricalData { Pins = Passive(3), Resistors = [new(1, 2, 220)], OneWayElements = [new(2, 3, 2, 10)] },
            null, rig.Vcc, -1, rig.Gnd);

        var engine = rig.Load();

        Assert.Equal(3.0 / 230, engine.Current(id, 0), Exact);
        Assert.Equal(3.0 / 230, engine.ResistorCurrent(id, 0), Exact);
    }

    [Fact]
    public void A_contact_and_a_resistor_in_one_part()
    {
        var rig = new Rig();
        var id = rig.Add(
            new ElectricalData { Pins = Passive(3), ControlCount = 1, Contacts = [new(1, 2, control: 0)], Resistors = [new(2, 3, 1000)] },
            null, rig.Vcc, -1, rig.Gnd);
        var engine = rig.Load();
        Assert.Equal(0, engine.ResistorCurrent(id, 0), Exact);

        engine.SetControl(id, 0, 1);

        Assert.Equal(0.005, engine.ResistorCurrent(id, 0), Exact);
    }
}
