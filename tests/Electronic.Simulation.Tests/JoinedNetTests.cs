using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;

namespace Electronic.Simulation.Tests;

/// <summary>Nets joined by closed contacts are one net: one noise for all its readers, one voltage kept (ADR-0018).</summary>
public sealed class JoinedNetTests
{
    private const double Exact = 1e-9;

    /// <summary>A chip on two nets, and what it reads of each at 64 instants.</summary>
    private static List<(int First, int Second)> Reads(
        Rig rig, ElectricalData data, int[] nets, Action<SimulationEngine> join)
    {
        var reads = new List<(int, int)>();
        PinGroup left = default, right = default;
        var chip = rig.Add(data,
            new TestChip(
                pins =>
                {
                    left = pins.Group([1]);
                    right = pins.Group([2]);
                },
                (in Pins pins) => reads.Add((pins.Read(left), pins.Read(right)))),
            nets);
        rig.With(chip, part => part with { Controls = [0] });
        var engine = rig.Load();
        join(engine);
        reads.Clear();
        for (var i = 1; i <= 64; i++)
        {
            engine.Advance(1);
            engine.SetControl(chip, 0, i & 1);
        }
        return reads;
    }

    private static void AssertOneNoise(List<(int First, int Second)> reads)
    {
        Assert.All(reads, read => Assert.Equal(read.First, read.Second));
        Assert.Contains(reads, read => read.First == 0);
        Assert.Contains(reads, read => read.First == 1);
    }

    [Fact]
    public void Two_nets_in_the_air_joined_by_a_contact_read_the_same_noise()
    {
        var rig = new Rig();
        var (first, second) = (rig.Net(), rig.Net());
        var button = rig.Button(first, second);

        AssertOneNoise(Reads(rig, TestParts.Chip(2, 0), [first, second, rig.Vcc, rig.Gnd],
            engine => engine.SetControl(button, 0, 1)));
    }

    [Fact]
    public void A_pin_wired_to_nothing_reads_the_noise_of_what_a_contact_joins_it_to()
    {
        var rig = new Rig();
        var first = rig.Net();
        // Control 0 closes a contact between the chip's own two pins; control 1 only wakes it.
        var reads = new List<(int, int)>();
        PinGroup left = default, right = default;
        var chip = rig.Add(TestParts.Chip(2, 0) with { ControlCount = 2, Contacts = [new(1, 2, control: 0)] },
            new TestChip(
                pins =>
                {
                    left = pins.Group([1]);
                    right = pins.Group([2]);
                },
                (in Pins pins) => reads.Add((pins.Read(left), pins.Read(right)))),
            first, -1, rig.Vcc, rig.Gnd);
        rig.With(chip, part => part with { Controls = [1, 0] });
        var engine = rig.Load();
        reads.Clear();
        for (var i = 1; i <= 64; i++)
        {
            engine.Advance(1);
            engine.SetControl(chip, 1, i & 1);
        }

        AssertOneNoise(reads);
    }

    /// <summary>Two nets, each driven as told then let go <paramref name="wait"/> ns apart, and a contact between them.</summary>
    private static (SimulationEngine Engine, int First, int Second, int Button) LetGo(int firstLevel, int secondLevel, long wait)
    {
        var rig = new Rig();
        var (first, second) = (rig.Net(), rig.Net());
        var a = rig.Lever(first, position: firstLevel);
        var b = rig.Lever(second, position: secondLevel);
        rig.Probe(first);
        rig.Probe(second);
        var button = rig.Button(first, second);
        var engine = rig.Load();
        engine.Advance(10_000);
        engine.SetControl(a, 0, 2);
        engine.Advance(wait);
        engine.SetControl(b, 0, 2);
        engine.Advance(10);
        return (engine, first, second, button);
    }

    [Fact]
    public void Two_floating_nets_joined_keep_the_average_of_their_voltages()
    {
        var (engine, first, second, button) = LetGo(1, 0, wait: 1000);

        engine.SetControl(button, 0, 1);

        foreach (var net in new[] { first, second })
        {
            Assert.Equal(2.5, engine.Read(net).Volts, Exact);
            Assert.True(engine.Read(net).IsFloating);
        }
        engine.SetControl(button, 0, 0);
        foreach (var net in new[] { first, second })
            Assert.Equal(2.5, engine.Read(net).Volts, Exact);
    }

    [Fact]
    public void Two_floating_nets_joined_keep_it_from_the_earlier_release()
    {
        var (engine, first, second, button) = LetGo(1, 1, wait: 1000);
        engine.SetControl(button, 0, 1);

        // The first was let go at 10 001 ns, the second at 11 001.
        engine.Advance(15_000 - engine.Now);
        Assert.Equal(Level.High, engine.Read(second).Level);
        engine.Advance(1);

        Assert.Equal(Level.Undefined, engine.Read(first).Level);
        Assert.Equal(Level.Undefined, engine.Read(second).Level);
    }

    [Fact]
    public void Joined_to_a_net_with_nothing_left_to_keep_a_net_keeps_nothing()
    {
        var (engine, first, second, button) = LetGo(1, 1, wait: 6000);

        engine.SetControl(button, 0, 1);

        Assert.Equal(Level.Undefined, engine.Read(first).Level);
        Assert.Equal(Level.Undefined, engine.Read(second).Level);
    }

    [Fact]
    public void Each_ground_reads_what_the_joined_net_keeps()
    {
        var rig = new Rig();
        var (power, first, second) = (rig.Net(), rig.Net(), rig.Net());
        // A second supply on the first: its chips count from 5 V, and drive 10 V for a 1, 5 V for a 0.
        rig.Add(TestParts.Supply(5), null, power, rig.Vcc);
        var a = rig.Add(TestParts.Chip(0, 1), new Lever(), first, power, rig.Vcc);
        var b = rig.Add(TestParts.Chip(0, 1), new Lever(), second, power, rig.Vcc);
        rig.With(a, part => part with { Controls = [1] });
        rig.With(b, part => part with { Controls = [0] });
        var main = new Probe(2);
        var mainId = rig.Chip(main, [first, second], []);
        rig.With(mainId, part => part with { Controls = [0] });
        var button = rig.Button(first, second);

        var reads = Reads(rig, TestParts.Chip(2, 0), [first, second, power, rig.Vcc], engine =>
        {
            engine.Advance(100);
            engine.SetControl(a, 0, 2);
            engine.SetControl(b, 0, 2);
            engine.Advance(10);
            engine.SetControl(button, 0, 1);
            main.Seen.Clear();
            engine.SetControl(mainId, 0, 1);
        });

        // 7.5 V: between the two levels from 5 V, a 1 from 0 V.
        AssertOneNoise(reads);
        Assert.Equal(0b11, Assert.Single(main.Seen).Value);
    }
}
