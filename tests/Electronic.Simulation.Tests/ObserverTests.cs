using Electronic.Contract;
using Electronic.Contract.Chips;

namespace Electronic.Simulation.Tests;

/// <summary>What a run observer sees of the parts it watches, when, and that it changes nothing (ADR-0030).</summary>
public sealed class ObserverTests
{
    private const long Microsecond = 1000;

    /// <summary>Three LEDs, each on a clock of its own with the same period: they change at the same instants.</summary>
    private static (SimulationEngine Engine, int[] Leds) ThreeBlinking()
    {
        var rig = new Rig();
        var leds = new int[3];
        for (var i = 0; i < 3; i++)
        {
            var net = rig.Net();
            rig.Drive(new Clock(500), net);
            leds[i] = rig.Led(net, rig.Gnd);
        }
        return (rig.Load(), leds);
    }

    [Fact]
    public void It_is_called_once_per_instant_and_sees_all_that_changed_then()
    {
        var (engine, leds) = ThreeBlinking();
        List<(long Now, bool First, bool Second, bool Third)> seen = [];
        var observer = new TestObserver((in ObservedParts parts) =>
            seen.Add((parts.Now, parts.IsLit(0, 0), parts.IsLit(1, 0), parts.IsLit(2, 0))));
        engine.Watch(observer, leds);

        engine.Advance(10 * Microsecond);

        Assert.Equal(1, observer.Begins);
        Assert.True(seen.Count >= 19);
        Assert.Equal(seen.Count, seen.Select(x => x.Now).Distinct().Count());
        Assert.All(seen, x => Assert.True(x.First == x.Second && x.Second == x.Third));
        Assert.All(seen.Zip(seen.Skip(1)), pair => Assert.NotEqual(pair.First.First, pair.Second.First));
    }

    [Fact]
    public void It_reads_what_the_engine_reads()
    {
        var rig = new Rig();
        var anode = rig.Net();
        var resistor = rig.Resistor(1000, rig.Vcc, anode);
        var led = rig.Led(anode, rig.Gnd);
        var engine = rig.Load();
        var read = false;
        var observer = new TestObserver(begin: (in ObservedParts parts) =>
        {
            read = true;
            Assert.Equal(2, parts.Count);
            Assert.Equal(engine.Now, parts.Now);
            Assert.Equal(engine.Current(led, 0), parts.Amperes(1, 0));
            Assert.Equal(engine.Brightness(led, 0), parts.Brightness(1, 0));
            Assert.True(parts.IsLit(1, 0));
            Assert.Equal(engine.Read(anode).Volts, parts.Volts(1, 1));
            Assert.Equal(engine.Read(anode).Volts, parts.Volts(0, 2));
            Assert.Equal(5, parts.Volts(0, 1));
            Assert.True(parts.IsHigh(0, 1));
            Assert.False(parts.IsHigh(1, 2));
        });

        engine.Watch(observer, [resistor, led]);

        Assert.True(read);
        Assert.Null(engine.ObserverFault);
    }

    [Fact]
    public void It_is_not_called_when_nothing_it_watches_changes()
    {
        var rig = new Rig();
        var steady = rig.Led(rig.Vcc, rig.Gnd);
        var net = rig.Net();
        rig.Drive(new Clock(500), net);
        rig.Led(net, rig.Gnd);
        var engine = rig.Load();
        var observer = new TestObserver();
        engine.Watch(observer, [steady]);

        engine.Advance(10 * Microsecond);

        Assert.Equal((1, 0), (observer.Begins, observer.Observes));
    }

    [Fact]
    public void Moving_a_control_keeps_the_watch_and_calls_it_if_something_changed()
    {
        var rig = new Rig();
        var anode = rig.Net();
        var button = rig.Button(rig.Vcc, anode);
        var led = rig.Led(anode, rig.Gnd);
        var engine = rig.Load();
        var lit = false;
        var observer = new TestObserver((in ObservedParts parts) => lit = parts.IsLit(0, 0));
        engine.Watch(observer, [led]);

        engine.SetControl(button, 0, 1);
        engine.SetControl(button, 0, 1);

        Assert.True(lit);
        Assert.Equal(1, observer.Observes);
        engine.SetControl(button, 0, 0);
        Assert.False(lit);
        Assert.Equal(2, observer.Observes);
    }

    [Fact]
    public void Raising_is_noted_once_until_the_host_takes_it()
    {
        var (engine, leds) = ThreeBlinking();
        var watch = engine.Watch(new TestObserver((in ObservedParts parts) => parts.Raise()), leds);
        Assert.False(watch.TakeRaised());

        engine.Advance(10 * Microsecond);

        Assert.True(watch.TakeRaised());
        Assert.False(watch.TakeRaised());
    }

    [Fact]
    public void A_dropped_watch_is_not_called_even_from_its_own_call()
    {
        var (engine, leds) = ThreeBlinking();
        RunWatch? watch = null;
        var dropping = new TestObserver((in ObservedParts parts) =>
        {
            parts.Raise();
            watch!.Drop();
        });
        var staying = new TestObserver();
        watch = engine.Watch(dropping, leds);
        var other = engine.Watch(staying, leds);

        engine.Advance(10 * Microsecond);

        Assert.Equal(1, dropping.Observes);
        Assert.False(watch.TakeRaised());
        Assert.True(staying.Observes >= 19);

        var count = staying.Observes;
        other.Drop();
        engine.Advance(10 * Microsecond);
        Assert.Equal(count, staying.Observes);
    }

    [Fact]
    public void Loading_and_dropping_all_end_every_watch()
    {
        var (engine, leds) = ThreeBlinking();
        var first = new TestObserver();
        var watch = engine.Watch(first, leds);
        engine.DropWatches();
        engine.Advance(10 * Microsecond);
        Assert.Equal(0, first.Observes);
        Assert.True(watch.IsDropped);

        var second = new TestObserver();
        watch = engine.Watch(second, leds);
        engine.Load(new Circuit(0, []));
        engine.Advance(10 * Microsecond);
        Assert.Equal(0, second.Observes);
        Assert.True(watch.IsDropped);
    }

    [Fact]
    public void A_part_that_is_not_there_cannot_be_watched()
    {
        var (engine, _) = ThreeBlinking();
        var observer = new TestObserver();

        Assert.Throws<ArgumentException>(() => engine.Watch(observer, [999]));
        Assert.Equal(0, observer.Begins);
    }

    [Theory]
    [InlineData(Wiring.Right)]
    [InlineData(Wiring.InTheAir)]
    [InlineData(Wiring.Opposed)]
    [InlineData(Wiring.WithLeds)]
    public void Watching_every_pin_changes_no_bus_cycle(Wiring wiring)
    {
        static (List<(long, int, int, bool)>, ulong, int) Run(Wiring wiring, bool watched)
        {
            var (rig, processor, _, _) = BusRig.Build(wiring);
            var engine = rig.Load(seed: 5);
            var observer = new TestObserver(ReadAll, ReadAll);
            if (watched) engine.Watch(observer, [.. rig.Parts.Select(part => part.Id)]);
            engine.Advance(500 * Microsecond);
            Assert.False(engine.IsStopped);
            return (processor.Cycles, engine.StateFingerprint(), observer.Observes);

            void ReadAll(in ObservedParts parts)
            {
                for (var part = 0; part < parts.Count; part++)
                    foreach (var pin in rig.Parts[part].Data.Pins)
                    {
                        parts.IsHigh(part, pin.Number);
                        parts.Volts(part, pin.Number);
                    }
            }
        }

        var (cycles, fingerprint, _) = Run(wiring, watched: false);
        var (seen, print, observes) = Run(wiring, watched: true);

        Assert.True(observes > 500);
        Assert.Equal(cycles, seen);
        Assert.Equal(fingerprint, print);
    }

    [Fact]
    public void An_undefined_level_reads_as_the_noise_a_chip_reads_at_that_instant()
    {
        var rig = new Rig();
        var (clock, floating) = (rig.Net(), rig.Net());
        rig.Drive(new Clock(500), clock);
        var probe = new Probe(width: 2, WakeOn.Change);
        rig.Chip(probe, [clock, floating], []);
        var resistor = rig.Resistor(1000, clock, rig.Net());
        var unwired = rig.Add(TestParts.Resistor(1000), null, floating, -1);
        var engine = rig.Load(seed: 3);
        List<(long Time, int Value)> seen = [];
        List<bool> alone = [];
        var observer = new TestObserver((in ObservedParts parts) =>
        {
            var high = parts.IsHigh(1, 1);
            Assert.Equal(high, parts.IsHigh(1, 1));
            seen.Add((parts.Now, (parts.IsHigh(0, 1) ? 1 : 0) | (high ? 2 : 0)));
            alone.Add(parts.IsHigh(1, 2));
        });
        engine.Watch(observer, [resistor, unwired]);
        var woken = probe.Seen.Count;

        engine.Advance(50 * Microsecond);

        Assert.Null(engine.ObserverFault);
        Assert.Equal(probe.Seen.Skip(woken), seen);
        Assert.Contains(seen, x => x.Value >= 2);
        Assert.Contains(seen, x => x.Value < 2);
        Assert.Contains(true, alone);
        Assert.Contains(false, alone);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_observer_that_throws_stops_the_run_and_is_named(bool inBegin)
    {
        var (engine, leds) = ThreeBlinking();
        var thrown = new InvalidOperationException("observer");
        ObservedAction fail = (in ObservedParts _) => throw thrown;
        var observer = inBegin ? new TestObserver(begin: fail) : new TestObserver(fail);

        var watch = engine.Watch(observer, leds);
        engine.Advance(10 * Microsecond);

        Assert.True(engine.IsStopped);
        Assert.Null(engine.Fault);
        Assert.Same(watch, engine.ObserverFault!.Watch);
        Assert.Same(thrown, engine.ObserverFault.Exception);
        Assert.Equal(inBegin ? 0 : 1, engine.ObserverFault.Time);
        Assert.Equal(engine.ObserverFault.Time, engine.Now);
        Assert.Equal(inBegin ? 0 : 1, observer.Observes);
        Assert.True(engine.Reports.IsEmpty);
        Assert.Throws<InvalidOperationException>(() => engine.Load(new Circuit(0, [])));

        var late = new TestObserver();
        Assert.True(engine.Watch(late, leds).IsDropped);
        Assert.Equal(0, late.Begins);
    }

    [Theory]
    [InlineData(0, 99)]
    [InlineData(5, 1)]
    public void Reading_what_is_not_there_is_the_observer_s_fault(int part, int pin)
    {
        var (engine, leds) = ThreeBlinking();

        engine.Watch(new TestObserver(begin: (in ObservedParts parts) => parts.Volts(part, pin)), leds);

        Assert.IsAssignableFrom<ArgumentException>(engine.ObserverFault!.Exception);
    }

    [Fact]
    public void An_observer_cannot_start_a_watch_from_inside_the_run()
    {
        var (engine, leds) = ThreeBlinking();
        engine.Watch(new TestObserver((in ObservedParts _) => engine.Watch(new TestObserver(), leds)), leds);

        engine.Advance(Microsecond);

        Assert.IsType<InvalidOperationException>(engine.ObserverFault!.Exception);
    }
}
