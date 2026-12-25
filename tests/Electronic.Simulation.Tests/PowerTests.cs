using Electronic.Contract.Electrical;
using Electronic.Contract.Chips;

namespace Electronic.Simulation.Tests;

/// <summary>A chip runs only on the right voltage, counted from its own ground (ADR-0017).</summary>
public sealed class PowerTests
{
    private const long HalfSecond = 500_000_000;

    /// <summary>A driver of 1 fed between two nets that the test wires.</summary>
    private static (int Chip, int Output) Fed(Rig rig, int power, int ground, TestChip? chip = null)
    {
        var output = rig.Net();
        PinGroup pin = default;
        chip ??= new TestChip(p => pin = p.Group([1]), (in Pins p) => p.Write(pin, 1));
        return (rig.Add(TestParts.Chip(0, 1), chip, output, power, ground), output);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void A_chip_whose_supply_is_not_wired_is_off_and_drives_nothing(bool power, bool ground)
    {
        var rig = new Rig();
        var (chip, output) = Fed(rig, power ? rig.Vcc : -1, ground ? rig.Gnd : -1);

        var engine = rig.Load();
        engine.Advance(1000);

        Assert.False(engine.IsPowered(chip));
        Assert.True(engine.Read(output).IsFloating);
    }

    [Fact]
    public void A_chip_below_its_voltage_is_off_and_never_burns()
    {
        var rig = new Rig();
        var low = rig.Net();
        rig.Add(TestParts.Supply(3), null, low, rig.Gnd);
        var (chip, _) = Fed(rig, low, rig.Gnd);

        var engine = rig.Load();
        engine.Advance(100 * HalfSecond);

        Assert.False(engine.IsPowered(chip));
        Assert.False(engine.IsChipBurnt(chip));
        Assert.Empty(engine.Reports.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_chip_over_its_voltage_or_reversed_is_off_and_burns_after_half_a_second(bool reversed)
    {
        var rig = new Rig();
        var high = rig.Net();
        rig.Add(TestParts.Supply(9), null, high, rig.Gnd);
        var (chip, output) = reversed ? Fed(rig, rig.Gnd, rig.Vcc) : Fed(rig, high, rig.Gnd);
        var engine = rig.Load();
        Assert.False(engine.IsPowered(chip));

        engine.Advance(HalfSecond - 1);
        Assert.False(engine.IsChipBurnt(chip));
        engine.Advance(1);

        Assert.True(engine.IsChipBurnt(chip));
        Assert.True(engine.Read(output).IsFloating);
        Assert.Equal([new SimulationReport(SimulationReportKind.ChipBurnOut, chip, 0, HalfSecond)], engine.Reports.ToArray());
    }

    [Fact]
    public void The_time_over_voltage_adds_up_and_a_burnt_chip_stays_off()
    {
        var rig = new Rig();
        var (high, rail) = (rig.Net(), rig.Net());
        rig.Add(TestParts.Supply(9), null, high, rig.Gnd);
        var over = rig.Button(high, rail);
        var right = rig.Button(rig.Vcc, rail);
        var (chip, _) = Fed(rig, rail, rig.Gnd);
        var engine = rig.Load();

        for (var press = 0; press < 2; press++)
        {
            engine.SetControl(over, 0, 1);
            engine.Advance(HalfSecond / 2);
            engine.SetControl(over, 0, 0);
            engine.Advance(HalfSecond);
        }
        engine.SetControl(right, 0, 1);

        Assert.True(engine.IsChipBurnt(chip));
        Assert.False(engine.IsPowered(chip));
    }

    [Fact]
    public void A_switch_in_the_supply_powers_the_chip_on_and_off_without_compiling_again()
    {
        var rig = new Rig();
        var rail = rig.Net();
        var button = rig.Button(rig.Vcc, rail);
        PinGroup pin = default;
        var chip = new TestChip(p => pin = p.Group([1]), (in Pins p) => p.Write(pin, 1));
        var (id, output) = Fed(rig, rail, rig.Gnd, chip);
        var engine = rig.Load();
        Assert.False(engine.IsPowered(id));

        engine.SetControl(button, 0, 1);
        engine.Advance(1);
        Assert.True(engine.IsPowered(id));
        Assert.Equal(Level.High, engine.Read(output).Level);

        engine.SetControl(button, 0, 0);
        Assert.False(engine.IsPowered(id));
        Assert.True(engine.Read(output).IsFloating);
        engine.SetControl(button, 0, 1);

        Assert.Equal(2, chip.PowerOns);
    }

    [Fact]
    public void What_a_chip_had_on_its_way_is_dropped_when_it_goes_off()
    {
        var rig = new Rig();
        var rail = rig.Net();
        var button = rig.Button(rig.Vcc, rail);
        PinGroup pin = default;
        var times = new List<long>();
        var chip = new TestChip(
            p => pin = p.Group([1]),
            (in Pins p) =>
            {
                if (p.TimeIsUp) times.Add(p.Now);
            },
            (in Pins p) =>
            {
                if (p.Now > 0) return;
                p.Write(pin, 1, after: 1000);
                p.WakeIn(1000);
            });
        var (_, output) = Fed(rig, rail, rig.Gnd, chip);
        var engine = rig.Load();
        engine.SetControl(button, 0, 1);
        engine.SetControl(button, 0, 0);
        engine.Advance(10);
        engine.SetControl(button, 0, 1);

        engine.Advance(5000);

        Assert.True(engine.Read(output).IsFloating);
        Assert.Empty(times);
    }

    [Fact]
    public void At_power_on_a_chip_reads_the_edges_from_what_its_pins_show()
    {
        var rig = new Rig();
        var (rail, clock) = (rig.Net(), rig.Net());
        var button = rig.Button(rig.Vcc, rail);
        var lever = rig.Lever(clock, position: 0);
        var probe = new Probe(1, WakeOn.Edge);
        rig.Add(TestParts.Chip(1, 0), probe, clock, rail, rig.Gnd);
        var engine = rig.Load();
        engine.SetControl(button, 0, 1);
        engine.SetControl(button, 0, 0);
        engine.SetControl(lever, 0, 1);
        engine.Advance(10);
        probe.Edges.Clear();

        engine.SetControl(button, 0, 1); // powered again with the clock at 1: no edge
        engine.SetControl(lever, 0, 0);
        engine.Advance(10);

        Assert.Equal([(10L, false, false), (11, false, true)], probe.Edges);
    }

    [Fact]
    public void A_chip_that_shares_no_ground_with_what_drives_a_net_reads_it_as_if_nothing_drove_it()
    {
        var rig = new Rig();
        var (otherPower, otherGround, net) = (rig.Net(), rig.Net(), rig.Net());
        rig.Add(TestParts.Supply(5), null, otherPower, otherGround);
        rig.Drive(new Driver(1), net);
        var (here, there) = (new Probe(), new Probe());
        rig.Chip(here, [net], []);
        rig.Add(TestParts.Chip(1, 0), there, net, otherPower, otherGround);

        var engine = rig.Load();
        engine.Advance(10);

        Assert.Equal(1, here.Last);
        Assert.Single(there.Seen); // its power-on only: the net floats for it
        Assert.Equal(Level.High, engine.Read(net).Level);
    }

    [Fact]
    public void Once_the_grounds_are_joined_the_net_is_read()
    {
        var rig = new Rig();
        var (otherPower, otherGround, net) = (rig.Net(), rig.Net(), rig.Net());
        rig.Add(TestParts.Supply(5), null, otherPower, otherGround);
        var ground = rig.Button(rig.Gnd, otherGround);
        rig.Drive(new Driver(1), net);
        var there = new Probe();
        rig.Add(TestParts.Chip(1, 0), there, net, otherPower, otherGround);
        var engine = rig.Load();
        engine.Advance(10_000);

        engine.SetControl(ground, 0, 1);

        Assert.Equal((10_000, 1), there.Seen[^1]);
    }

    [Fact]
    public void A_push_button_pulls_a_net_low_against_a_pull_up()
    {
        var rig = new Rig();
        var net = rig.Net();
        var pull = rig.Resistor(1000, net, rig.Vcc);
        var button = rig.Button(net, rig.Gnd);
        var probe = rig.Probe(net);
        var engine = rig.Load();
        Assert.Equal(1, probe.Last);

        engine.SetControl(button, 0, 1);
        Assert.Equal(new NetReading(0, Level.Low, false), engine.Read(net));
        Assert.Equal(0, probe.Last);
        Assert.Equal(-0.005, engine.ResistorCurrent(pull, 0), 1e-9);

        engine.SetControl(button, 0, 0);
        Assert.Equal(1, probe.Last);
        Assert.Equal(3, probe.Seen.Count);
    }

    [Theory]
    [InlineData(PinKind.Power, false)]
    [InlineData(PinKind.Power, true)]
    [InlineData(PinKind.Ground, false)]
    [InlineData(PinKind.Ground, true)]
    public void A_chip_with_two_pins_of_one_kind_needs_both_at_the_right_place(PinKind kind, bool wired)
    {
        var rig = new Rig();
        var high = rig.Net();
        rig.Add(TestParts.Supply(9), null, high, rig.Gnd);
        var data = TestParts.Chip(0, 0);
        data = data with { Pins = [.. data.Pins, new(3, kind)] };
        // A second power pin on 9 V is over; a second ground pin on 9 V puts the power pin under it.
        var chip = rig.Add(data, new TestChip(_ => { }, (in Pins _) => { }), rig.Vcc, rig.Gnd, wired ? high : -1);
        var engine = rig.Load();
        Assert.False(engine.IsPowered(chip));

        engine.Advance(HalfSecond);

        Assert.Equal(wired, engine.IsChipBurnt(chip));
    }

    [Fact]
    public void A_chip_of_another_supply_reads_a_main_rail_only_while_the_grounds_are_joined()
    {
        var rig = new Rig();
        var (power, ground) = (rig.Net(), rig.Net());
        rig.Add(TestParts.Supply(5), null, power, ground);
        var link = rig.Button(rig.Gnd, ground);
        PinGroup pin = default;
        var seen = new List<int>();
        var reader = new TestChip(p => pin = p.Group([1]), (in Pins p) => seen.Add(p.Read(pin)));
        var chip = rig.Add(TestParts.Chip(1, 0) with { ControlCount = 1 }, reader, rig.Vcc, power, ground);
        rig.With(chip, part => part with { Controls = [0] });
        var engine = rig.Load();
        engine.SetControl(link, 0, 1);
        engine.Advance(10);
        engine.SetControl(chip, 0, 1);
        Assert.Equal(1, seen[^1]);

        engine.SetControl(link, 0, 0);
        engine.Advance(10_000);
        seen.Clear();
        for (var i = 0; i < 64; i++)
        {
            engine.Advance(1);
            engine.SetControl(chip, 0, i & 1);
        }

        // Nothing holds it for that chip any more: it reads noise.
        Assert.Contains(0, seen);
        Assert.Contains(1, seen);
    }
}
