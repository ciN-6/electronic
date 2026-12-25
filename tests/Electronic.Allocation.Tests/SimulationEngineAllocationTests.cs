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
}
