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

    [Fact]
    public void A_group_over_nets_side_by_side_across_two_words_is_read_pin_by_pin()
    {
        var rig = new Rig();
        var nets = rig.Nets(65);
        // Their bits follow the widest groups: 31, then 30, then what the reader of 10 adds, across the 64th bit.
        void Put(int first, int width, int value)
        {
            PinGroup pins = default;
            rig.Chip(new TestChip(p => pins = p.Group([.. Enumerable.Range(1, width)]), (in Pins p) => p.Write(pins, value)),
                [], nets[first..(first + width)]);
        }
        const int Low = 0x2AAAAAAA, Middle = 0x15555555, Top = 0b1011;
        Put(0, 31, Low);
        Put(31, 30, Middle);
        Put(61, 4, Top);
        var probe = new Probe(10);
        rig.Chip(probe, nets[55..65], []);
        var engine = rig.Load();

        engine.Advance(10);

        Assert.Equal((Middle >> (55 - 31)) | (Top << 6), probe.Last);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void A_chip_reads_a_digital_net_from_its_own_ground(int level)
    {
        var rig = new Rig();
        var (high, middle, net) = (rig.Net(), rig.Net(), rig.Net());
        rig.Add(TestParts.Supply(10), null, high, rig.Gnd);
        // From 0 V the net is at 5 or 10 V; from the chips' ground, on 5 V, at 0 or 5 V.
        rig.Add(TestParts.Chip(0, 1), new Driver(level), net, high, middle);
        rig.Add(TestParts.Supply(5), null, middle, rig.Gnd);
        var probe = new Probe();
        rig.Add(TestParts.Chip(1, 0), probe, net, high, middle);
        var engine = rig.Load();

        engine.Advance(10);

        Assert.False(engine.IsSolved(net));
        Assert.Equal(level, probe.Last);
    }

    [Fact]
    public void A_pull_resistor_is_judged_from_the_ground_of_the_chips_that_read()
    {
        var rig = new Rig();
        var (high, middle, net) = (rig.Net(), rig.Net(), rig.Net());
        rig.Add(TestParts.Supply(10), null, high, rig.Gnd);
        rig.Add(TestParts.Supply(5), null, middle, rig.Gnd);
        rig.Resistor(1000, net, middle); // 5 V, a 0 for them
        var probe = new Probe();
        rig.Add(TestParts.Chip(1, 0), probe, net, high, middle);

        var engine = rig.Load();

        Assert.Equal(0, probe.Last);
    }

    [Fact]
    public void A_net_is_judged_against_the_lowest_LowVolts_of_its_readers()
    {
        var rig = new Rig();
        var net = rig.Net();
        rig.Resistor(200, net, rig.Vcc);
        var lever = rig.Lever(net); // at 0, against the pull-up: 1 V
        var strict = new Probe();
        rig.Chip(strict, [net], [], thresholds: new(0.5, 3.5));
        var lax = new Probe();
        rig.Chip(lax, [net], [], thresholds: new(1.5, 3.5));
        var engine = rig.Load();
        engine.Advance(10);

        engine.SetControl(lever, 0, 0);
        engine.Advance(10);

        Assert.Equal(1.0, engine.Read(net).Volts, 1e-9);
        Assert.Equal(0, lax.Last);
        Assert.Single(strict.Seen); // undefined for it: nothing to be woken for
    }

    [Fact]
    public void A_chip_reads_a_rail_from_its_own_ground()
    {
        var rig = new Rig();
        var (high, middle) = (rig.Net(), rig.Net());
        rig.Add(TestParts.Supply(10), null, high, rig.Gnd);
        rig.Add(TestParts.Supply(5), null, middle, rig.Gnd);
        var probe = new Probe();
        rig.Add(TestParts.Chip(1, 0), probe, rig.Vcc, high, middle);

        rig.Load();

        Assert.Equal(0, probe.Last); // 5 V, the voltage of its ground
    }

    [Fact]
    public void A_drive_against_a_pull_up_is_judged_from_the_ground_of_the_chips_that_read()
    {
        var rig = new Rig();
        var (power, below, net) = (rig.Net(), rig.Net(), rig.Net());
        rig.Add(TestParts.Supply(3.6), null, power, rig.Gnd);
        rig.Add(TestParts.Supply(1.4), null, rig.Gnd, below);
        rig.Resistor(100, net, rig.Vcc);
        var lever = rig.Add(TestParts.Chip(0, 1), new Lever(), net, power, below);
        rig.With(lever, part => part with { Controls = [2] });
        var probe = new Probe();
        rig.Add(TestParts.Chip(1, 0), probe, net, power, below);
        var engine = rig.Load();
        engine.Advance(10);

        // Driven to 0, the net is at 0.73 V: a 0 from 0 V, but 2.13 V from their ground, which is no level.
        engine.SetControl(lever, 0, 0);
        engine.Advance(10);

        Assert.Single(probe.Seen);
    }
}
