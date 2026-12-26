using Electronic.Contract;
using Electronic.Contract.Chips;
using Electronic.Simulation;
using Electronic.Simulation.Tests;

namespace Electronic.Allocation.Tests;

/// <summary>The loop of the engine allocates nothing: <see cref="SimulationEngine.Advance"/> and <see cref="SimulationEngine.SetControl"/>.</summary>
public sealed class SimulationEngineAllocationTests
{
    private const long Microsecond = 1000, Millisecond = 1_000_000, Second = 1_000 * Millisecond;

    /// <summary>
    /// What the run allocates. It is run twice, each time on a fresh engine: the first time pays for what the runtime makes
    /// once.
    /// </summary>
    private static long Allocated(Func<Action> prepare)
    {
        prepare()();
        var run = prepare();
        var before = GC.GetAllocatedBytesForCurrentThread();
        run();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Theory]
    [InlineData(Wiring.Right)]
    [InlineData(Wiring.Crossed)]
    [InlineData(Wiring.InTheAir)]
    [InlineData(Wiring.Opposed)]
    [InlineData(Wiring.WithLeds)]
    public void A_bus_with_memories_at_1_MHz(Wiring wiring)
    {
        var allocated = Allocated(() =>
        {
            var (rig, processor, _, _) = BusRig.Build(wiring, room: 5000);
            var engine = rig.Load();
            return () =>
            {
                for (var i = 0; i < 100; i++)
                    engine.Advance(30 * Microsecond);
                Assert.True(processor.Cycles.Count > 2900);
            };
        });

        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData(Wiring.Right)]
    [InlineData(Wiring.InTheAir)]
    [InlineData(Wiring.WithLeds)]
    public void A_bus_watched_by_an_observer_that_reads_everything_and_raises(Wiring wiring)
    {
        var allocated = Allocated(() =>
        {
            var (rig, processor, _, _) = BusRig.Build(wiring, room: 5000);
            var engine = rig.Load();
            var observer = new TestObserver((in ObservedParts parts) =>
            {
                for (var part = 0; part < parts.Count; part++)
                {
                    var data = rig.Parts[part].Data;
                    for (var i = 0; i < data.Pins.Count; i++)
                    {
                        parts.IsHigh(part, data.Pins[i].Number);
                        parts.Volts(part, data.Pins[i].Number);
                    }
                    for (var i = 0; i < data.OneWayElements.Count; i++)
                    {
                        parts.Amperes(part, i);
                        parts.Brightness(part, i);
                        parts.IsLit(part, i);
                    }
                }
                parts.Raise();
            });
            var watch = engine.Watch(observer, [.. rig.Parts.Select(part => part.Id)]);
            return () =>
            {
                for (var i = 0; i < 100; i++)
                {
                    engine.Advance(30 * Microsecond);
                    Assert.True(watch.TakeRaised());
                }
                Assert.True(processor.Cycles.Count > 2900 && !engine.IsStopped);
            };
        });

        Assert.Equal(0, allocated);
    }

    [Fact]
    public void A_button_moved_in_a_supply_and_against_a_pull_up()
    {
        var allocated = Allocated(() =>
        {
            var rig = new Rig();
            var (clock, rail, net, output) = (rig.Net(), rig.Net(), rig.Net(), rig.Net());
            rig.Drive(new Clock(500), clock);
            var feed = rig.Button(rig.Vcc, rail);
            rig.Add(TestParts.Chip(1, 1), new Inverter(delay: 20), clock, output, rail, rig.Gnd);
            rig.Resistor(1000, net, rig.Vcc);
            var button = rig.Button(net, rig.Gnd);
            rig.Chip(new Inverter(delay: 100), [net], [rig.Net()]);
            var lever = rig.Lever(rig.Net(), position: 0);
            var engine = rig.Load();
            return () =>
            {
                for (var i = 0; i < 200; i++)
                {
                    engine.SetControl(feed, 0, i & 1);
                    engine.SetControl(button, 0, i >> 1 & 1);
                    engine.SetControl(lever, 0, i % 3);
                    engine.Advance(7 * Microsecond);
                }
            };
        });

        Assert.Equal(0, allocated);
    }

    [Fact]
    public void A_chip_that_asks_again_and_again_to_be_woken_later_and_writes_over_what_is_on_its_way()
    {
        var allocated = Allocated(() =>
        {
            var rig = new Rig();
            var (clock, output) = (rig.Net(), rig.Net());
            rig.Drive(new Clock(50), clock);
            rig.Chip(new Watchdog(), [clock], [output]);
            var engine = rig.Load();
            return () => engine.Advance(10 * Millisecond);
        });

        Assert.Equal(0, allocated);
    }

    [Fact]
    public void An_LED_a_chip_and_supplies_that_burn_out()
    {
        var allocated = Allocated(() =>
        {
            var rig = new Rig();
            var (net, high, other) = (rig.Net(), rig.Net(), rig.Net());
            rig.Drive(new Clock(100 * Millisecond), net);
            var blinking = rig.Led(net, rig.Gnd);
            var steady = rig.Led(rig.Vcc, rig.Gnd);
            rig.Add(TestParts.Supply(9), null, high, rig.Gnd);
            var overfed = rig.Add(TestParts.Chip(0, 1), new Driver(1), rig.Net(), high, rig.Gnd);
            var shorted = rig.Add(TestParts.Supply(3), null, other, rig.Net());
            var bridge = rig.Button(other, rig.Gnd);
            var back = rig.Button(rig.Parts[^2].NetOfPin[2], other);
            var engine = rig.Load();
            return () =>
            {
                engine.SetControl(bridge, 0, 1);
                engine.SetControl(back, 0, 1);
                for (var i = 0; i < 40; i++)
                    engine.Advance(100 * Millisecond);
                Assert.True(engine.IsElementBurnt(blinking, 0) && engine.IsElementBurnt(steady, 0));
                Assert.True(engine.IsChipBurnt(overfed) && engine.IsSupplyBurnt(shorted, 0));
                Assert.True(engine.Reports.Length >= 4);
            };
        });

        Assert.Equal(0, allocated);
    }

    /// <summary>At each edge of the clock on pin 1, asks to be woken in a millisecond and writes pin 2 in 20 µs.</summary>
    private sealed class Watchdog : IChip
    {
        private PinGroup _clock, _out;
        private int _value;

        public void Declare(IPinDeclarations pins)
        {
            _clock = pins.Group([1], WakeOn.Edge);
            _out = pins.Group([2]);
        }

        public void Wake(in Pins pins)
        {
            pins.WakeIn(1_000_000);
            pins.Write(_out, _value ^= 1, after: 20_000);
        }
    }
}
