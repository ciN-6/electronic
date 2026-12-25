using Electronic.Contract.Chips;

namespace Electronic.Simulation.Tests;

/// <summary>Compiling again while running: the parts left in place keep their state (the "Recompiling" of the spec).</summary>
public sealed class RecompileTests
{
    private const long Millisecond = 1_000_000, Second = 1_000 * Millisecond;

    /// <summary>A clock, a divider by two and a probe on the divider's output.</summary>
    private static (Rig Rig, int Clock, int Divided, TestChip Divider) Divided(long halfPeriod = 100)
    {
        var rig = new Rig();
        var (clock, q) = (rig.Net(), rig.Net());
        rig.Drive(new Clock(halfPeriod), clock);
        PinGroup into = default, outOf = default;
        var level = 0;
        var divider = new TestChip(
            pins =>
            {
                into = pins.Group([1], WakeOn.Rise);
                outOf = pins.Group([2]);
            },
            (in Pins pins) =>
            {
                if (pins.Rose(into)) level ^= 1;
                pins.Write(outOf, level);
            });
        rig.Chip(divider, [clock], [q]);
        return (rig, clock, q, divider);
    }

    [Fact]
    public void A_part_left_in_place_keeps_its_state_and_is_not_powered_on_again()
    {
        var (rig, _, q, divider) = Divided();
        var engine = rig.Load();
        engine.Advance(350);
        var before = engine.Read(q);

        rig.Resistor(1000, rig.Net(), rig.Gnd);
        rig.Probe(q);
        engine.Load(rig.Build());

        Assert.Equal(before, engine.Read(q));
        Assert.Equal(1, divider.PowerOns);
        engine.Advance(200);
        Assert.NotEqual(before.Level, engine.Read(q).Level);
    }

    [Fact]
    public void The_run_is_the_same_as_without_compiling_again()
    {
        static ulong Run(bool again)
        {
            var (rig, _, _, _) = Divided();
            var engine = rig.Load();
            for (var i = 0; i < 40; i++)
            {
                engine.Advance(37);
                if (again) engine.Load(rig.Build());
            }
            return engine.StateFingerprint();
        }

        Assert.Equal(Run(false), Run(true));
    }

    [Fact]
    public void Writes_wakes_and_requests_on_their_way_are_kept()
    {
        var rig = new Rig();
        var net = rig.Net();
        PinGroup pin = default;
        var woken = new List<long>();
        var chip = new TestChip(
            pins => pin = pins.Group([1]),
            (in Pins pins) =>
            {
                if (pins.TimeIsUp) woken.Add(pins.Now);
            },
            (in Pins pins) =>
            {
                pins.Write(pin, 1, after: 500);
                pins.WakeIn(700);
            });
        rig.Drive(chip, net);
        var engine = rig.Load();
        engine.Advance(100);

        engine.Load(rig.Build());
        engine.Advance(1000);

        Assert.Equal(Level.High, engine.Read(net).Level);
        Assert.Equal([700], woken);
    }

    [Fact]
    public void A_part_that_is_new_or_has_another_chip_starts_afresh_and_one_gone_drives_no_more()
    {
        var rig = new Rig();
        var net = rig.Net();
        var first = new TestChip(_ => { }, (in Pins _) => { });
        var id = rig.Chip(first, [], []);
        var driver = rig.Drive(new Driver(1), net);
        var engine = rig.Load();
        engine.Advance(10);

        var second = new TestChip(_ => { }, (in Pins _) => { });
        rig.With(id, part => part with { Chip = second });
        rig.Remove(driver);
        engine.Load(rig.Build());

        Assert.Equal((1, 1), (second.PowerOns, second.Wakes));
        Assert.True(engine.Read(net).IsFloating);
    }

    [Fact]
    public void A_chip_still_powered_is_woken_only_by_pins_that_now_read_otherwise()
    {
        var rig = new Rig();
        var (high, low) = (rig.Net(), rig.Net());
        rig.Drive(new Driver(1), high);
        rig.Drive(new Driver(0), low);
        var probe = new Probe();
        var id = rig.Chip(probe, [high], []);
        var engine = rig.Load();
        engine.Advance(10);
        probe.Seen.Clear();

        engine.Load(rig.Build());
        Assert.Empty(probe.Seen);
        rig.With(id, part => part with { NetOfPin = new Dictionary<int, int>(part.NetOfPin) { [1] = low } });
        engine.Load(rig.Build());

        Assert.Equal([(10, 0)], probe.Seen);
    }

    [Fact]
    public void A_floating_net_keeps_its_voltage_and_the_time_it_was_released()
    {
        var rig = new Rig();
        var net = rig.Net();
        var lever = rig.Lever(net, position: 1);
        var engine = rig.Load();
        engine.Advance(10);
        engine.SetControl(lever, 0, 2);
        engine.Advance(1000); // released at 11

        rig.With(lever, part => part with { Controls = [2] });
        rig.Probe(net);
        engine.Load(rig.Build());

        Assert.Equal(new NetReading(5, Level.High, true), engine.Read(net));
        engine.Advance(11 + 5000 - engine.Now - 1);
        Assert.Equal(Level.High, engine.Read(net).Level);
        engine.Advance(1);
        Assert.Equal(Level.Undefined, engine.Read(net).Level);
    }

    [Fact]
    public void A_net_whose_driver_is_taken_out_keeps_the_voltage_from_that_instant()
    {
        var rig = new Rig();
        var (net, other) = (rig.Net(), rig.Net());
        var driver = rig.Drive(new Driver(1), net);
        rig.Probe(net);
        var engine = rig.Load();
        engine.Advance(10_000);

        rig.Remove(driver);
        engine.Load(rig.Build());
        engine.Advance(4999);

        Assert.Equal(new NetReading(5, Level.High, true), engine.Read(net));
        Assert.True(engine.Read(other).IsFloating);
        engine.Advance(1);
        Assert.Equal(Level.Undefined, engine.Read(net).Level);
    }

    [Fact]
    public void Overloads_burnt_elements_and_brightness_stay_with_the_part()
    {
        var rig = new Rig();
        var bridge = rig.Button(rig.Vcc, rig.Gnd);
        var anode = rig.Net();
        var led = rig.Led(anode, rig.Gnd);
        var feed = rig.Button(rig.Vcc, anode);
        var engine = rig.Load();
        engine.SetControl(feed, 0, 1);
        engine.Advance(50 * Millisecond);
        var (overload, sum) = (engine.Overload(led, 0), engine.BrightnessSum(led, 0));
        engine.SetControl(feed, 0, 0);
        engine.SetControl(bridge, 0, 1);
        engine.Advance(100 * Millisecond);
        var short_ = engine.SupplyOverload(rig.Supply, 0);
        engine.SetControl(bridge, 0, 0);

        rig.With(feed, part => part with { Controls = [0] });
        engine.Load(rig.Build());

        Assert.Equal(overload, engine.Overload(led, 0));
        Assert.Equal(sum, engine.BrightnessSum(led, 0));
        Assert.Equal(short_, engine.SupplyOverload(rig.Supply, 0));

        engine.SetControl(feed, 0, 1);
        engine.Advance(Second);
        Assert.True(engine.IsElementBurnt(led, 0));
        engine.Load(rig.Build());
        Assert.True(engine.IsElementBurnt(led, 0));

        // A new LED in its place starts afresh.
        rig.With(led, part => part with { Data = TestParts.Led() });
        engine.Load(rig.Build());
        Assert.False(engine.IsElementBurnt(led, 0));
        Assert.Equal(0, engine.Overload(led, 0));
    }

    [Fact]
    public void A_control_that_differs_in_the_new_circuit_wakes_its_chip()
    {
        var rig = new Rig();
        var net = rig.Net();
        var lever = rig.Lever(net, position: 0);
        var engine = rig.Load();
        engine.Advance(10);

        rig.With(lever, part => part with { Controls = [1] });
        engine.Load(rig.Build());
        engine.Advance(1);

        Assert.Equal(Level.High, engine.Read(net).Level);
    }

    public static TheoryData<string> Wrong => ["pin", "net", "power", "ground pins", "control", "id", "element"];

    [Theory]
    [MemberData(nameof(Wrong))]
    public void A_wrong_circuit_is_refused_and_the_run_goes_on_as_it_was(string what)
    {
        var rig = new Rig();
        var net = rig.Net();
        var id = rig.Drive(new Driver(1), net);
        var engine = rig.Load();
        engine.Advance(10);

        var data = TestParts.Chip(0, 1);
        Func<CircuitPart, CircuitPart> change = what switch
        {
            "pin" => part => part with { NetOfPin = new Dictionary<int, int> { [9] = 0 } },
            "net" => part => part with { NetOfPin = new Dictionary<int, int> { [1] = 1000 } },
            "power" => part => part with { Data = data with { Power = null } },
            "ground pins" => part => part with { Data = data with { Pins = [.. data.Pins.Take(2)] }, NetOfPin = new Dictionary<int, int>() },
            "control" => part => part with { Data = data with { Contacts = [new(1, 2, 0)] } },
            "id" => part => part with { Id = rig.Supply },
            _ => part => part with { BurntElements = [0] },
        };
        rig.With(id, change);

        Assert.Throws<ArgumentException>(() => engine.Load(rig.Build()));
        engine.Advance(10);
        Assert.Equal(Level.High, engine.Read(net).Level);
    }

    [Fact]
    public void What_a_removed_chip_had_on_its_way_is_dropped()
    {
        var rig = new Rig();
        var (first, second) = (rig.Net(), rig.Net());
        PinGroup a = default, b = default;
        var woken = 0;
        var chip = rig.Chip(new TestChip(
            pins =>
            {
                a = pins.Group([1]);
                b = pins.Group([2]);
            },
            (in Pins pins) =>
            {
                woken++;
                pins.Write(a, 1, after: 100);
                pins.Write(b, 1, after: 100);
                pins.WakeIn(100);
            }), [], [first, second]);
        var engine = rig.Load();

        rig.Remove(chip);
        engine.Load(rig.Build());
        engine.Advance(1000);

        Assert.Equal(1, woken);
        Assert.True(engine.Read(first).IsFloating);
        Assert.True(engine.Read(second).IsFloating);
    }

    [Fact]
    public void A_circuit_loaded_again_has_room_for_its_reports_beside_those_not_cleared()
    {
        var rig = new Rig();
        List<int> Leds() => [.. Enumerable.Range(0, 6).Select(_ => rig.Led(rig.Vcc, rig.Gnd))];
        var first = Leds();
        var engine = rig.Load();
        engine.Advance(Second);
        foreach (var led in first)
            rig.Remove(led);
        Leds();

        engine.Load(rig.Build());
        engine.Advance(Second);

        Assert.Equal(12, engine.Reports.Length);
    }
}
