using Electronic.Contract.Chips;

namespace Electronic.Simulation.Tests;

/// <summary>Nets the solver is kept out of: drivers weighted by conductance, floating nets, noise (ADR-0018).</summary>
public sealed class DigitalNetTests
{
    [Fact]
    public void A_net_an_output_drives_reads_its_level_after_the_write_lands()
    {
        var rig = new Rig();
        var net = rig.Net();
        rig.Drive(new Driver(1), net);

        var engine = rig.Load();
        Assert.True(engine.Read(net).IsFloating);
        engine.Advance(1);

        Assert.Equal(new NetReading(5, Level.High, false), engine.Read(net));
    }

    [Theory]
    [InlineData(50, 50, 2.5, Level.Undefined)]
    [InlineData(50, 500, 5.0 * 500 / 550, Level.High)]
    [InlineData(500, 50, 5.0 * 50 / 550, Level.Low)]
    public void Two_outputs_opposed_pull_by_their_conductances(double oneOhms, double zeroOhms, double volts, Level level)
    {
        var rig = new Rig();
        var net = rig.Net();
        rig.Drive(new Driver(1), net, oneOhms);
        rig.Drive(new Driver(0), net, zeroOhms);

        var engine = rig.Load();
        engine.Advance(1);

        var reading = engine.Read(net);
        Assert.Equal(volts, reading.Volts, 1e-6);
        Assert.Equal(level, reading.Level);
        Assert.False(reading.IsFloating);
    }

    [Fact]
    public void A_resistor_to_a_rail_pulls_a_net_nothing_drives_and_gives_way_to_an_output()
    {
        var rig = new Rig();
        var net = rig.Net();
        var pull = rig.Resistor(10_000, net, rig.Vcc);
        var lever = rig.Lever(net);
        var probe = rig.Probe(net);

        var engine = rig.Load();
        Assert.Equal(new NetReading(5, Level.High, false), engine.Read(net));
        Assert.Equal(1, probe.Last);

        engine.SetControl(lever, 0, 0);
        engine.Advance(1);
        Assert.Equal(5.0 * 50 / 10_050, engine.Read(net).Volts, 1e-6);
        Assert.Equal(0, probe.Last);
        Assert.Equal((engine.Read(net).Volts - 5) / 10_000, engine.ResistorCurrent(pull, 0), 1e-9);
    }

    [Fact]
    public void A_pull_up_and_a_pull_down_leave_the_voltage_of_a_divider()
    {
        var rig = new Rig();
        var net = rig.Net();
        rig.Resistor(1000, net, rig.Vcc);
        rig.Resistor(1500, net, rig.Gnd);

        var engine = rig.Load();

        Assert.Equal(3, engine.Read(net).Volts, 1e-9);
        Assert.Equal(Level.Undefined, engine.Read(net).Level);
        Assert.False(engine.IsSolved(net));
    }

    [Fact]
    public void A_net_never_driven_floats_undefined()
    {
        var rig = new Rig();
        var net = rig.Net();
        rig.Probe(net);

        var engine = rig.Load();

        Assert.Equal(new NetReading(0, Level.Undefined, true), engine.Read(net));
    }

    [Fact]
    public void A_released_net_keeps_its_voltage_for_5_microseconds_and_not_a_nanosecond_more()
    {
        var rig = new Rig();
        var net = rig.Net();
        var lever = rig.Lever(net, position: 1);
        var engine = rig.Load();
        engine.Advance(100);

        engine.SetControl(lever, 0, 2);
        engine.Advance(1); // released at 101

        Assert.Equal(new NetReading(5, Level.High, true), engine.Read(net));
        engine.Advance(4999);
        Assert.Equal(Level.High, engine.Read(net).Level);
        engine.Advance(1);
        Assert.Equal(new NetReading(5, Level.Undefined, true), engine.Read(net));
    }

    [Fact]
    public void A_released_net_is_noise_after_5_microseconds_the_same_for_every_chip_and_for_every_run_of_one_seed()
    {
        static (List<int> First, List<int> Second) Run(ulong seed)
        {
            var rig = new Rig();
            var (net, clock) = (rig.Net(), rig.Net());
            var lever = rig.Lever(net, position: 1);
            rig.Drive(new Clock(700), clock);
            var (first, second) = (new List<int>(), new List<int>());
            rig.Chip(Reader(first, twice: false), [net, clock], []);
            rig.Chip(Reader(second, twice: true), [net, clock], []);
            var engine = rig.Load(seed);
            engine.Advance(10);
            engine.SetControl(lever, 0, 2);
            engine.Advance(200_000);
            return (first, second);
        }

        var (one, other) = Run(3);

        Assert.Equal(one, other);
        Assert.Equal(1, one[0]);
        Assert.Contains(0, one);
        Assert.Contains(1, one.Skip(8));
        Assert.Equal(one, Run(3).First);
        Assert.NotEqual(one, Run(4).First);
    }

    private static TestChip Reader(List<int> seen, bool twice)
    {
        PinGroup net = default, clock = default;
        return new TestChip(
            pins =>
            {
                net = pins.Group([1]);
                clock = pins.Group([2], WakeOn.Rise);
            },
            (in Pins pins) =>
            {
                if (!pins.Rose(clock)) return;
                if (twice) pins.Read(net);
                seen.Add(pins.Read(net));
            });
    }

    [Fact]
    public void Two_outputs_opposed_on_part_of_a_group_leave_its_other_pins_as_they_are()
    {
        var rig = new Rig();
        var bus = rig.Nets(8);
        rig.Chip(Writer(0b1010_1010), [], bus);
        rig.Drive(new Driver(1), bus[0]);
        rig.Drive(new Driver(0), bus[1], outputOhms: 500);
        var probe = new Probe(8);
        rig.Chip(probe, bus, []);

        var engine = rig.Load();
        engine.Advance(1);

        Assert.Equal(0b1010_1010, probe.Last & 0b1111_1110);
        Assert.Equal(2.5, engine.Read(bus[0]).Volts, 1e-6);
        Assert.Equal(Level.High, engine.Read(bus[1]).Level);
    }

    private static TestChip Writer(int value)
    {
        PinGroup bus = default;
        return new TestChip(pins => bus = pins.Group([1, 2, 3, 4, 5, 6, 7, 8]), (in Pins pins) => pins.Write(bus, value));
    }

    [Fact]
    public void An_output_to_a_rail_is_weighed_against_the_rail_it_cannot_move()
    {
        var rig = new Rig();
        rig.Drive(new Driver(0), rig.Vcc);

        var engine = rig.Load();
        engine.Advance(1);

        Assert.Equal(new NetReading(5, Level.High, false), engine.Read(rig.Vcc));
    }

    [Fact]
    public void A_pin_in_the_air_reads_noise_of_its_own_and_wakes_nothing()
    {
        var rig = new Rig();
        var clock = rig.Net();
        rig.Drive(new Clock(100), clock);
        var seen = new List<int>();
        PinGroup air = default, tick = default;
        var chip = new TestChip(
            pins =>
            {
                air = pins.Group([1, 2], WakeOn.Change);
                tick = pins.Group([3], WakeOn.Rise);
            },
            (in Pins pins) => seen.Add(pins.Read(air)));
        rig.Chip(chip, [-1, -1, clock], []);

        var engine = rig.Load();
        engine.Advance(20_000);

        Assert.Equal(101, chip.Wakes); // power-on and 100 rises
        Assert.Equal([0, 1, 2, 3], seen.Distinct().Order());
    }
}
