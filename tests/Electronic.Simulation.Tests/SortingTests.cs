namespace Electronic.Simulation.Tests;

/// <summary>What is wired decides which nets go to the solver, never how the controls are set (ADR-0028).</summary>
public sealed class SortingTests
{
    public enum Where
    {
        Nowhere,
        OnAnOutput,
        BetweenTheRails,
        BehindAResistor,
    }

    [Theory]
    [InlineData(Where.Nowhere, new int[0])]
    [InlineData(Where.OnAnOutput, new[] { 0 })]
    [InlineData(Where.BetweenTheRails, new int[0])]
    [InlineData(Where.BehindAResistor, new[] { 0, 3 })]
    public void The_nets_an_LED_touches_are_solved_and_the_bus_reads_the_same(Where where, int[] solved)
    {
        var rig = new Rig();
        var bus = rig.Nets(3);
        var behind = rig.Net();
        var clock = rig.Net();
        rig.Drive(new Clock(500), clock);
        var counter = new Counter();
        rig.Chip(counter, [clock], bus);
        var values = new List<int>();
        Electronic.Contract.Chips.PinGroup address = default, tick = default;
        rig.Chip(
            new TestChip(
                pins =>
                {
                    address = pins.Group([1, 2, 3]);
                    tick = pins.Group([4], Electronic.Contract.Chips.WakeOn.Rise);
                },
                (in Electronic.Contract.Chips.Pins pins) =>
                {
                    if (pins.Rose(tick)) values.Add(pins.Read(address));
                }),
            [.. bus, clock], []);
        switch (where)
        {
            case Where.OnAnOutput:
                rig.Led(bus[0], rig.Gnd);
                break;
            case Where.BetweenTheRails:
                rig.Led(rig.Vcc, rig.Gnd);
                break;
            case Where.BehindAResistor:
                rig.Resistor(1000, bus[0], behind);
                rig.Led(behind, rig.Gnd);
                break;
        }

        var engine = rig.Load();
        engine.Advance(20_000);

        int[] candidates = [.. bus, behind];
        Assert.Equal(solved, Enumerable.Range(0, 4).Where(i => engine.IsSolved(candidates[i])));
        // An LED straight on an output of 50 Ω holds its line at 2.5 V, which reads as noise; the other lines are untouched.
        var sound = where == Where.OnAnOutput ? 0b110 : 0b111;
        Assert.Equal(20, values.Count);
        Assert.Equal(Enumerable.Range(0, 20).Select(i => i % 8 & sound), values.Select(value => value & sound));
    }

    [Fact]
    public void A_resistor_to_a_rail_leaves_its_net_digital_and_a_contact_does_not()
    {
        var rig = new Rig();
        var (pulled, switched, between, other) = (rig.Net(), rig.Net(), rig.Net(), rig.Net());
        rig.Resistor(1000, pulled, rig.Vcc);
        rig.Button(switched, rig.Gnd);
        rig.Resistor(1000, between, other);

        var engine = rig.Load();

        Assert.False(engine.IsSolved(pulled));
        Assert.True(engine.IsSolved(switched));
        Assert.True(engine.IsSolved(between));
        Assert.True(engine.IsSolved(other));
        Assert.False(engine.IsSolved(rig.Vcc));
    }

    [Fact]
    public void A_net_of_a_second_supply_joined_to_the_first_by_a_resistor_is_seen_from_the_first()
    {
        var rig = new Rig();
        var (plus, minus, pulled) = (rig.Net(), rig.Net(), rig.Net());
        rig.Add(TestParts.Supply(5), null, plus, minus);
        rig.Resistor(10_000, rig.Vcc, minus);
        rig.Resistor(10, pulled, plus);
        rig.Add(TestParts.Chip(1, 0), new Probe(), pulled, plus, minus);

        var engine = rig.Load();

        Assert.Equal(new NetReading(10, Level.High, false), engine.Read(pulled));
    }

    [Fact]
    public void A_net_read_from_two_grounds_or_pulled_to_a_rail_of_another_supply_is_solved()
    {
        var rig = new Rig();
        var (plus, minus, shared, pulled) = (rig.Net(), rig.Net(), rig.Net(), rig.Net());
        rig.Add(TestParts.Supply(5), null, plus, minus);
        rig.Probe(shared);
        rig.Add(TestParts.Chip(1, 0), new Probe(), shared, plus, minus);
        rig.Probe(pulled);
        rig.Resistor(1000, pulled, plus);

        var engine = rig.Load();

        Assert.True(engine.IsSolved(shared));
        Assert.True(engine.IsSolved(pulled));
    }
}

/// <summary>Counts the rising edges of pin 1 on pins 2 to 4.</summary>
internal sealed class Counter : Electronic.Contract.Chips.IChip
{
    private Electronic.Contract.Chips.PinGroup _clock, _value;
    private int _count;

    public void Declare(Electronic.Contract.Chips.IPinDeclarations pins)
    {
        _clock = pins.Group([1], Electronic.Contract.Chips.WakeOn.Rise);
        _value = pins.Group([2, 3, 4]);
    }

    public void Wake(in Electronic.Contract.Chips.Pins pins)
    {
        if (pins.Rose(_clock)) _count++;
        pins.Write(_value, _count);
    }
}
