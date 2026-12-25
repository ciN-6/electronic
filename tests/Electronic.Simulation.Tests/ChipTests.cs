using Electronic.Contract.Chips;

namespace Electronic.Simulation.Tests;

/// <summary>When a chip is woken, what it is told, and what it may ask (ADR-0019).</summary>
public sealed class ChipTests
{
    [Fact]
    public void Power_on_comes_once_followed_by_a_wake_at_the_same_instant()
    {
        var rig = new Rig();
        var order = new List<string>();
        var chip = new TestChip(_ => { }, (in Pins pins) => order.Add($"wake {pins.Now}"), (in Pins pins) => order.Add($"on {pins.Now}"));
        rig.Chip(chip, [], []);

        rig.Load().Advance(1000);

        Assert.Equal(["on 0", "wake 0"], order);
    }

    [Fact]
    public void A_change_wakes_the_chips_that_listen_and_no_others()
    {
        var rig = new Rig();
        var net = rig.Net();
        var lever = rig.Lever(net, position: 0);
        var change = rig.Probe(net);
        var never = rig.Probe(net, WakeOn.Never);
        var rise = rig.Probe(net, WakeOn.Rise);
        var fall = rig.Probe(net, WakeOn.Fall);
        var edge = rig.Probe(net, WakeOn.Edge);
        var engine = rig.Load();
        engine.Advance(10);

        engine.SetControl(lever, 0, 1);
        engine.Advance(10);
        engine.SetControl(lever, 0, 0);
        engine.Advance(10);

        Assert.Equal([0, 1, 11, 21], change.Seen.Select(s => s.Time));
        Assert.Equal([0], never.Seen.Select(s => s.Time));
        Assert.Equal([(0L, false, false), (11, true, false)], rise.Edges);
        Assert.Equal([(0L, false, false), (21, false, true)], fall.Edges);
        Assert.Equal([(0L, false, false), (11, true, false), (21, false, true)], edge.Edges);
    }

    [Fact]
    public void An_undefined_level_makes_no_edge_and_the_edge_is_from_the_last_defined_one()
    {
        var rig = new Rig();
        var net = rig.Net();
        var lever = rig.Lever(net, position: 0);
        var edge = rig.Probe(net, WakeOn.Edge);
        var change = rig.Probe(net);
        var engine = rig.Load();
        engine.Advance(10);

        // 0, undefined, 1 is one edge; 1, undefined, 1 none.
        foreach (var position in new[] { 2, 1, 2, 1 })
        {
            engine.SetControl(lever, 0, position);
            engine.Advance(10_000);
        }

        Assert.Equal([(0L, false, false), (10_011, true, false)], edge.Edges);
        // A defined level after an undefined one is a change.
        Assert.Equal([0, 1, 10_011, 30_011], change.Seen.Select(s => s.Time));
    }

    [Fact]
    public void A_level_that_comes_back_before_the_net_turns_undefined_is_no_change()
    {
        var rig = new Rig();
        var net = rig.Net();
        var lever = rig.Lever(net, position: 1);
        var change = rig.Probe(net);
        var engine = rig.Load();
        engine.Advance(10);

        engine.SetControl(lever, 0, 2);
        engine.Advance(4000);
        engine.SetControl(lever, 0, 1);
        engine.Advance(10);

        Assert.Equal([0, 1], change.Seen.Select(s => s.Time));
    }

    [Fact]
    public void Rose_holds_for_one_wake_only()
    {
        var rig = new Rig();
        var net = rig.Net();
        var lever = rig.Lever(net, position: 0);
        var seen = new List<(long, bool)>();
        PinGroup pin = default;
        var chip = rig.Chip(new TestChip(p => pin = p.Group([1], WakeOn.Rise), (in Pins p) => seen.Add((p.Now, p.Rose(pin)))), [net], []);
        rig.Controls(chip, 0);
        var engine = rig.Load();
        engine.Advance(10);
        engine.SetControl(lever, 0, 1);
        engine.Advance(1);

        engine.SetControl(chip, 0, 1); // woken again at the same instant

        Assert.Equal([(0, false), (11, true), (11, false)], seen);
    }

    [Fact]
    public void A_chip_with_a_delay_is_woken_once_its_inputs_have_held_still()
    {
        var rig = new Rig();
        var (first, second) = (rig.Net(), rig.Net());
        var a = rig.Lever(first, position: 0);
        var b = rig.Lever(second, position: 0);
        var probe = new Probe(2, delay: 100);
        rig.Chip(probe, [first, second], []);
        var engine = rig.Load();
        engine.Advance(1000);
        probe.Seen.Clear();

        engine.SetControl(a, 0, 1);
        engine.Advance(60);
        engine.SetControl(b, 0, 1);
        engine.Advance(500);

        Assert.Equal([(1161, 0b11)], probe.Seen);
    }

    [Fact]
    public void A_chip_is_woken_once_every_group_has_held_still_for_its_own_delay_and_an_edge_wakes_at_once()
    {
        var rig = new Rig();
        var nets = rig.Nets(3);
        var levers = nets.Select(net => rig.Lever(net, position: 0)).ToArray();
        var seen = new List<long>();
        var chip = new TestChip(
            pins =>
            {
                pins.Group([1], WakeOn.Change, delay: 200);
                pins.Group([2], WakeOn.Change, delay: 20);
                pins.Group([3], WakeOn.Rise);
            },
            (in Pins pins) => seen.Add(pins.Now));
        rig.Chip(chip, nets, []);
        var engine = rig.Load();
        engine.Advance(1000);
        seen.Clear();

        engine.SetControl(levers[0], 0, 1); // lands at 1001, due 1201
        engine.Advance(10);
        engine.SetControl(levers[1], 0, 1); // lands at 1011, held for 20 at 1031, the other not before 1201
        engine.Advance(10);
        engine.SetControl(levers[2], 0, 1); // an edge at 1021
        engine.Advance(1000);

        Assert.Equal([1021, 1201], seen);
    }

    [Fact]
    public void A_chip_that_asks_to_be_woken_has_one_request_at_a_time()
    {
        var rig = new Rig();
        var times = new List<(long, bool)>();
        var chip = new TestChip(
            _ => { },
            (in Pins pins) => times.Add((pins.Now, pins.TimeIsUp)),
            (in Pins pins) =>
            {
                pins.WakeIn(50);
                pins.WakeIn(80);
            });
        rig.Chip(chip, [], []);

        rig.Load().Advance(1000);

        Assert.Equal([(0, false), (80, true)], times);
    }

    [Fact]
    public void A_write_lands_after_its_time_and_takes_the_place_of_one_not_landed()
    {
        var rig = new Rig();
        var net = rig.Net();
        var probe = rig.Probe(net);
        PinGroup output = default;
        rig.Drive(new TestChip(
            pins => output = pins.Group([1]),
            (in Pins _) => { },
            (in Pins pins) =>
            {
                pins.Write(output, 1, after: 20);
                pins.Write(output, 0, after: 50);
            }), net);

        rig.Load().Advance(1000);

        Assert.Equal((50L, 0), probe.Seen[^1]);
        Assert.DoesNotContain(probe.Seen, s => s.Time == 20);
    }

    [Fact]
    public void What_a_chip_writes_is_not_seen_at_the_instant_it_writes()
    {
        var rig = new Rig();
        var (input, first, second) = (rig.Net(), rig.Net(), rig.Net());
        var lever = rig.Lever(input, position: 0);
        rig.Chip(new Inverter(), [input], [first]);
        rig.Chip(new Inverter(), [first], [second]);
        var probe = rig.Probe(second);
        var engine = rig.Load();
        engine.Advance(100);
        probe.Seen.Clear();

        engine.SetControl(lever, 0, 1);
        engine.Advance(100);

        Assert.Equal([(103L, 1)], probe.Seen); // lever, inverter, inverter: 1 ns each
    }

    [Fact]
    public void Each_chip_has_its_own_random_sequence_from_the_seed_and_the_part()
    {
        static ulong[] Run(ulong seed)
        {
            var rig = new Rig();
            var drawn = new ulong[2];
            for (var i = 0; i < 2; i++)
            {
                var slot = i;
                rig.Chip(new TestChip(_ => { }, (in Pins pins) => drawn[slot] = pins.Random.NextUInt64()), [], []);
            }
            rig.Load(seed);
            return drawn;
        }

        Assert.NotEqual(Run(1)[0], Run(1)[1]);
        Assert.Equal(Run(1), Run(1));
        Assert.NotEqual(Run(1), Run(2));
    }

    public static TheoryData<string> WrongUses => ["write 0", "wake 0", "input", "control", "group", "rose"];

    [Theory]
    [MemberData(nameof(WrongUses))]
    public void A_wrong_use_of_pins_stops_the_engine_with_a_fault(string use)
    {
        var rig = new Rig();
        var (input, output) = (rig.Net(), rig.Net());
        PinGroup into = default, outOf = default;
        var id = rig.Chip(new TestChip(
            pins =>
            {
                into = pins.Group([1]);
                outOf = pins.Group([2]);
            },
            (in Pins pins) =>
            {
                switch (use)
                {
                    case "write 0": pins.Write(outOf, 1, after: 0); break;
                    case "wake 0": pins.WakeIn(0); break;
                    case "input": pins.Write(into, 1); break;
                    case "control": pins.Control(0); break;
                    case "group": pins.Read(new PinGroup(7)); break;
                    case "rose": pins.Rose(into); break;
                }
            }), [input], [output]);

        var engine = rig.Load();

        Assert.True(engine.IsStopped);
        Assert.Equal(id, engine.Fault!.PartId);
        Assert.Equal(new SimulationReport(SimulationReportKind.PartFault, id, 0, 0), Assert.Single(engine.Reports.ToArray()));
    }

    [Theory]
    [InlineData(0, WakeOn.Never, 0)]
    [InlineData(32, WakeOn.Never, 0)]
    [InlineData(2, WakeOn.Rise, 0)]
    [InlineData(1, WakeOn.Never, 5)]
    [InlineData(1, WakeOn.Rise, 5)]
    public void A_group_that_breaks_the_rules_stops_the_engine(int width, WakeOn wake, int delay)
    {
        var rig = new Rig();
        var id = rig.Chip(new TestChip(pins => pins.Group([.. Enumerable.Range(1, width)], wake, delay), (in Pins _) => { }),
            rig.Nets(32), []);

        var engine = rig.Load();

        Assert.IsType<ArgumentException>(engine.Fault!.Exception, exactMatch: false);
        Assert.Equal(id, engine.Fault.PartId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_exception_while_loading_stops_the_engine_instead_of_throwing(bool declaring)
    {
        var rig = new Rig();
        var net = rig.Net();
        static void Throw() => throw new NotSupportedException();
        var id = rig.Chip(
            new TestChip(
                _ =>
                {
                    if (declaring) Throw();
                },
                (in Pins _) => { },
                (in Pins _) => Throw()),
            [], []);
        rig.Drive(new Driver(1), net);

        var engine = rig.Load();
        engine.Advance(1000);

        Assert.Equal(id, engine.Fault!.PartId);
        Assert.IsType<NotSupportedException>(engine.Fault.Exception);
        Assert.Equal(0, engine.Now);
        Assert.True(engine.Read(net).IsFloating);
        Assert.Single(engine.Reports.ToArray());
    }

    [Fact]
    public void A_chip_that_throws_stops_the_engine_at_that_instant()
    {
        var rig = new Rig();
        var net = rig.Net();
        rig.Drive(new Clock(100), net);
        var thrown = new InvalidOperationException("boom");
        var id = rig.Chip(new TestChip(
            pins => pins.Group([1], WakeOn.Rise),
            (in Pins pins) =>
            {
                if (pins.Now > 0) throw thrown;
            }), [net], []);
        var engine = rig.Load();

        engine.Advance(1000);

        Assert.True(engine.IsStopped);
        Assert.Equal(101, engine.Now);
        Assert.Equal(new PartFault(id, thrown, 101), engine.Fault);
        engine.Advance(1000);
        Assert.Equal(101, engine.Now);
        Assert.Single(engine.Reports.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Of_two_chips_that_throw_at_one_instant_the_lowest_part_is_the_fault(bool reverse)
    {
        var rig = new Rig();
        var net = rig.Net();
        rig.Drive(new Clock(100), net);
        int Thrower() => rig.Chip(new TestChip(
            pins => pins.Group([1], WakeOn.Rise),
            (in Pins pins) =>
            {
                if (pins.Now > 0) throw new NotSupportedException();
            }), [net], []);
        var first = Thrower();
        Thrower();
        var probe = rig.Probe(net);
        var engine = rig.Load(options: new EngineOptions { ReverseTies = reverse });

        engine.Advance(1000);

        Assert.Equal(first, engine.Fault!.PartId);
        Assert.Equal(new SimulationReport(SimulationReportKind.PartFault, first, 0, 101), Assert.Single(engine.Reports.ToArray()));
        Assert.Equal(101, probe.Seen[^1].Time);
    }

    [Fact]
    public void A_lower_part_that_throws_at_PowerOn_is_the_fault_before_a_higher_one_that_throws_in_Declare()
    {
        var rig = new Rig();
        var low = rig.Chip(new TestChip(_ => { }, (in Pins _) => { }, (in Pins _) => throw new NotSupportedException()), [], []);
        rig.Chip(new TestChip(_ => throw new NotSupportedException(), (in Pins _) => { }), [], []);

        var engine = rig.Load();

        Assert.Equal(low, engine.Fault!.PartId);
        Assert.Single(engine.Reports.ToArray());
    }

    [Fact]
    public void A_stopped_engine_takes_no_circuit_again()
    {
        var rig = new Rig();
        rig.Chip(new TestChip(_ => throw new NotSupportedException(), (in Pins _) => { }), [], []);
        var engine = rig.Load();

        var refused = Assert.Throws<InvalidOperationException>(() => engine.Load(rig.Build()));

        Assert.Contains("new engine", refused.Message);
    }

    [Fact]
    public void A_control_moved_wakes_the_chip_at_no_delay_and_the_same_value_does_not()
    {
        var rig = new Rig();
        var seen = new List<int>();
        var chip = new TestChip(_ => { }, (in Pins pins) => seen.Add(pins.Control(0)));
        var id = rig.Chip(chip, [], []);
        rig.Controls(id, 3);
        var engine = rig.Load();

        engine.SetControl(id, 0, 3);
        engine.SetControl(id, 0, 4);

        Assert.Equal([3, 4], seen);
        Assert.Equal(0, engine.Now);
        Assert.Throws<ArgumentException>(() => engine.SetControl(99, 0, 1));
        Assert.Throws<ArgumentException>(() => engine.SetControl(id, 1, 1));
    }

    [Fact]
    public void A_part_has_the_controls_its_data_says_at_0_when_the_circuit_gives_none()
    {
        var rig = new Rig();
        var seen = new List<int>();
        var chip = new TestChip(_ => { }, (in Pins pins) => seen.Add(pins.Control(1)));
        var id = rig.Add(TestParts.Chip(0, 0) with { ControlCount = 2 }, chip, rig.Vcc, rig.Gnd);
        var engine = rig.Load();

        engine.SetControl(id, 1, 7);

        Assert.Equal([0, 7], seen);
        Assert.Throws<ArgumentException>(() => engine.SetControl(id, 2, 1));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void A_part_is_given_a_value_for_each_of_its_controls_or_none(int values)
    {
        var rig = new Rig();
        var id = rig.Add(TestParts.Chip(0, 0) with { ControlCount = 2 }, null, rig.Vcc, rig.Gnd);
        rig.With(id, part => part with { Controls = new int[values] });

        Assert.Throws<ArgumentException>(() => rig.Load());
    }

    [Fact]
    public void A_contact_names_a_control_the_part_has()
    {
        var rig = new Rig();
        var id = rig.Add(TestParts.Button() with { ControlCount = 0 }, null, rig.Vcc, rig.Gnd);
        rig.With(id, part => part with { Controls = [0] });

        Assert.Throws<ArgumentException>(() => rig.Load());
    }

    [Fact]
    public void One_chip_instance_is_in_one_part_only()
    {
        var rig = new Rig();
        var chip = new TestChip(_ => { }, (in Pins _) => { });
        rig.Chip(chip, [], []);
        rig.Chip(chip, [], []);

        var refused = Assert.Throws<ArgumentException>(() => rig.Load());

        Assert.Contains("chip", refused.Message);
    }
}
