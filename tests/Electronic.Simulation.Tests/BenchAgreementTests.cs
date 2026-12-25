using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;
using Electronic.Contract.Testing;

namespace Electronic.Simulation.Tests;

/// <summary>
/// A chip meets on the part test bench the rules it meets in the engine. Each case plays one script against one chip on both,
/// the engine's by a driver chip that always wins over the chip under test.
/// </summary>
/// <remarks>
/// Two things the scripts stay clear of. A chip reading an undefined pin gets noise drawn otherwise on each side, so no script
/// has a chip act on one, and the chips drive nothing from their power-on reads. And the bench acts at its present instant,
/// after what the chip had due there, where the engine gathers both into one wake, so no step falls on such an instant.
/// </remarks>
public sealed class BenchAgreementTests
{
    /// <summary>One thing done from outside at an instant: pins driven to a value, pins let go, or control 0 moved.</summary>
    private sealed record Step(long At, int[] Pins, int? Value = null, int? Control = null);

    private static Step Drive(long at, int value, params int[] pins) => new(at, pins, value);
    private static Step LetGo(long at, params int[] pins) => new(at, pins);
    private static Step Turn(long at, int control) => new(at, [], Control: control);

    [Fact]
    public void A_delayed_gate_is_woken_and_answers_alike() => Agree(
        new Spec([PinKind.Input, PinKind.Input, PinKind.Output], [new([1, 2], WakeOn.Change, 18), new([3])],
            (in Pins pins, PinGroup[] g) => pins.Write(g[1], pins.Read(g[0]) == 0b11 ? 0 : 1)),
        Drive(100, 0b11, 1, 2),
        Drive(200, 0, 1),
        // A glitch shorter than the delay, which puts it back.
        Drive(300, 1, 1), Drive(310, 0, 1),
        // Let go and driven again within the 5 µs, then after them.
        LetGo(400, 2), Drive(1400, 1, 2),
        LetGo(2000, 2), Drive(9000, 1, 2),
        Drive(9500, 1, 1));

    [Fact]
    public void A_flip_flop_is_told_the_same_edges() => Agree(
        new Spec([PinKind.Input, PinKind.Input, PinKind.Output], [new([1]), new([2], WakeOn.Rise), new([3])],
            (in Pins pins, PinGroup[] g) =>
            {
                if (pins.Rose(g[1])) pins.Write(g[2], pins.Read(g[0]), 10);
            }),
        Drive(100, 1, 1),
        // The first level of the clock is no edge.
        Drive(200, 0, 2), Drive(300, 1, 2), Drive(400, 0, 2),
        Drive(500, 0, 1), Drive(600, 1, 2),
        // 1, undefined, 1 is no edge; 1, undefined, 0 is one, and so is the 1 that follows.
        LetGo(700, 2), Drive(7000, 1, 2),
        LetGo(8000, 2), Drive(15000, 0, 2), Drive(15100, 1, 2),
        Drive(15200, 1, 1), Drive(15300, 0, 2), Drive(15400, 1, 2));

    [Fact]
    public void A_divider_asking_to_be_woken_ticks_alike() => Agree(
        new Spec([PinKind.Output], [new([1])],
            (in Pins pins, PinGroup[] g) =>
            {
                if (pins.Now > 0 && !pins.TimeIsUp) return;
                pins.WakeIn(100);
                pins.Write(g[0], (int)(pins.Now / 100 % 2));
            },
            ActsAtPowerOn: true),
        // Held from outside against the chip, then let go: the chip drives it still.
        Drive(1050, 0, 1), LetGo(1650, 1));

    [Fact]
    public void A_port_with_a_direction_drives_and_reads_alike() => Agree(
        new Spec(
            [.. Enumerable.Repeat(PinKind.Input, 8), .. Enumerable.Repeat(PinKind.Output, 4)],
            [new([1, 2, 3, 4], WakeOn.Change), new([5, 6, 7, 8], WakeOn.Change), new([9, 10, 11, 12], WakeOn.Change)],
            (in Pins pins, PinGroup[] g) => pins.WriteOnly(g[2], pins.Read(g[0]), pins.Read(g[1]))),
        Drive(100, 0x35, 1, 2, 3, 4, 5, 6, 7, 8),
        // The two pins the port leaves alone, from outside.
        Drive(200, 0b10, 11, 12),
        // One it drives high, held low against it.
        Drive(300, 0, 9), LetGo(400, 9),
        // Let go for more than 5 µs: the port pins undefined, then a value pin, which wakes the chip when driven again.
        LetGo(500, 11, 12), Drive(7000, 0b01, 11, 12),
        LetGo(8000, 1), Drive(15000, 1, 1),
        Drive(16000, 0xF, 5, 6, 7, 8));

    [Fact]
    public void A_chip_with_a_control_is_woken_by_it_alike() => Agree(
        new Spec([PinKind.Input, PinKind.Output], [new([1], WakeOn.Change, 50), new([2])],
            (in Pins pins, PinGroup[] g) => pins.Write(g[1], pins.Read(g[0]) ^ pins.Control(0))),
        Drive(100, 1, 1),
        Turn(200, 1), Turn(300, 1), Turn(400, 0),
        // Moved while the delay of a change runs.
        Drive(500, 0, 1), Turn(520, 1),
        LetGo(600, 1), Drive(7000, 0, 1),
        Turn(8000, 0));

    private static void Agree(Spec spec, params Step[] script)
    {
        var numbers = Enumerable.Range(1, spec.Kinds.Length).ToArray();
        var data = new ElectricalData
        {
            Pins = [.. spec.Kinds.Select((kind, i) => new PinData(i + 1, kind))],
        };

        ChipTestBench? bench = null;
        var onBench = new Logged(spec, pin => bench is null ? PinLevel.Undefined : bench.Level(pin));

        var rig = new Rig();
        var nets = rig.Nets(spec.Kinds.Length);
        SimulationEngine? engine = null;
        var onEngine = new Logged(spec, pin => engine!.Read(nets[pin - 1]).Level switch
        {
            Level.Low => PinLevel.Low,
            Level.High => PinLevel.High,
            _ => PinLevel.Undefined,
        });

        var part = rig.Add(
            data with
            {
                Pins = [.. data.Pins, new(numbers.Length + 1, PinKind.Power), new(numbers.Length + 2, PinKind.Ground)],
                Power = new(4, 6),
            },
            onEngine, [.. nets, rig.Vcc, rig.Gnd]);
        rig.With(part, p => p with { Controls = [0] });
        rig.Add(TestParts.Chip(0, numbers.Length, outputOhms: 0.001), new Player(numbers.Length, script),
            [.. nets, rig.Vcc, rig.Gnd]);

        engine = new SimulationEngine(seed: 1);
        engine.Load(rig.Build());
        bench = new ChipTestBench(onBench, data, seed: 1, 0);

        var end = script[^1].At + 1000;
        for (long now = 0; now <= end; now++)
        {
            if (now > 0)
            {
                bench.Advance(1);
                engine.Advance(1);
            }
            foreach (var step in script)
            {
                if (step.At != now) continue;
                if (step.Control is { } control)
                {
                    bench.SetControl(0, control);
                    engine.SetControl(part, 0, control);
                }
                else if (step.Value is { } value) bench.Drive(step.Pins, value);
                else bench.Release(step.Pins);
            }

            foreach (var pin in numbers)
            {
                var expected = bench.Level(pin) switch
                {
                    PinLevel.Low => Level.Low,
                    PinLevel.High => Level.High,
                    _ => Level.Undefined,
                };
                var actual = engine.Read(nets[pin - 1]).Level;
                if (expected != actual) Assert.Fail($"Pin {pin} at {now} ns: {expected} on the bench, {actual} in the engine.");
            }
        }

        Assert.False(engine.IsStopped);
        Assert.Equal(onBench.Wakes, onEngine.Wakes);
        Assert.True(onBench.Wakes.Count > 2, "The script woke the chip too little to tell anything.");
    }

    private delegate void Act(in Pins pins, PinGroup[] groups);

    private sealed record Declared(int[] Pins, WakeOn Wake = WakeOn.Never, int Delay = 0);

    /// <summary>A chip under test: its pins from 1, its groups, and what a wake does.</summary>
    private sealed record Spec(PinKind[] Kinds, Declared[] Groups, Act Act, bool ActsAtPowerOn = false);

    /// <summary>The chip under test, noting what it is told at each wake, undefined pins shown as such.</summary>
    private sealed class Logged(Spec spec, Func<int, PinLevel> levelOf) : IChip
    {
        private readonly PinGroup[] _groups = new PinGroup[spec.Groups.Length];

        public List<string> Wakes { get; } = [];

        public void Declare(IPinDeclarations pins)
        {
            for (var g = 0; g < _groups.Length; g++)
                _groups[g] = pins.Group(spec.Groups[g].Pins, spec.Groups[g].Wake, spec.Groups[g].Delay);
        }

        public void Wake(in Pins pins)
        {
            var line = $"{pins.Now} ns, control {pins.Control(0)}{(pins.TimeIsUp ? ", time is up" : "")}";
            for (var g = 0; g < _groups.Length; g++)
            {
                var declared = spec.Groups[g];
                var read = pins.Read(_groups[g]);
                line += ", " + string.Concat(declared.Pins
                    .Select((pin, bit) => levelOf(pin) == PinLevel.Undefined ? "?" : $"{read >> bit & 1}")
                    .Reverse());
                if (declared.Wake is WakeOn.Rise or WakeOn.Fall or WakeOn.Edge)
                    line += (pins.Rose(_groups[g]) ? " rose" : "") + (pins.Fell(_groups[g]) ? " fell" : "");
            }
            Wakes.Add(line);

            if (pins.Now > 0 || spec.ActsAtPowerOn) spec.Act(in pins, _groups);
        }
    }

    /// <summary>Plays the drives of a script in the engine, each write sent 1 ns before the instant it is to land at.</summary>
    private sealed class Player(int width, Step[] script) : IChip
    {
        private readonly Step[] _drives = [.. script.Where(step => step.Control is null)];
        private PinGroup _pins;
        private int _next, _value, _driven;

        public void Declare(IPinDeclarations pins) => _pins = pins.Group([.. Enumerable.Range(1, width)]);

        public void Wake(in Pins pins)
        {
            if (_next < _drives.Length && _drives[_next].At == pins.Now + 1)
            {
                var step = _drives[_next++];
                for (var i = 0; i < step.Pins.Length; i++)
                {
                    var mask = 1 << (step.Pins[i] - 1);
                    _driven = step.Value is null ? _driven & ~mask : _driven | mask;
                    _value = (step.Value >> i & 1) == 1 ? _value | mask : _value & ~mask;
                }
                pins.WriteOnly(_pins, _value, _driven);
            }
            if (_next < _drives.Length) pins.WakeIn(_drives[_next].At - 1 - pins.Now);
        }
    }
}
