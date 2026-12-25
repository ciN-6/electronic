using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;

namespace Electronic.Simulation.Tests;

/// <summary>
/// Chips, resistors, buttons, LEDs and a second supply wired at random, controls moved at random: what every chip reads is the
/// same whether the nets are grouped, solved, or their events taken in the other order.
/// </summary>
public sealed class RandomWiringTests
{
    private const int Block = 50;

    private static (List<(long, int, int)> Reads, ulong Fingerprint) Run(int number, EngineOptions options)
    {
        var random = new Random(number);
        var rig = new Rig();
        var (power, ground) = (rig.Net(), rig.Net());
        rig.Add(TestParts.Supply(random.Next(2) == 0 ? 5 : 3.3), null, power, ground);
        int[] nets = [.. rig.Nets(random.Next(4, 14))];
        int Pick() => nets[random.Next(nets.Length)];
        int Anywhere() => random.Next(8) switch { 0 => rig.Vcc, 1 => rig.Gnd, 2 => power, 3 => ground, _ => Pick() };
        var controls = new List<(int Part, int Positions)>();
        var reads = new List<(long, int, int)>();

        for (var i = random.Next(2, 6); i > 0; i--)
            controls.Add((rig.Lever(Pick(), random.Next(3), outputOhms: random.Next(3) == 0 ? 500 : 50), 3));
        for (var i = random.Next(0, 3); i > 0; i--)
            rig.Drive(new Clock(random.Next(50, 7000)), Pick());
        for (var i = random.Next(0, 4); i > 0; i--)
            rig.Chip(new Inverter(random.Next(2) * random.Next(1, 200)), [Pick()], [Pick()]);
        for (var i = random.Next(1, 4); i > 0; i--)
        {
            var (slot, width) = (i, random.Next(1, 5));
            PinGroup into = default;
            var chip = new TestChip(
                pins => into = pins.Group([.. Enumerable.Range(1, width)], width == 1 && slot % 2 == 0 ? WakeOn.Edge : WakeOn.Change),
                (in Pins pins) => reads.Add((pins.Now, slot, pins.Read(into))));
            var inputs = Enumerable.Range(0, width).Select(_ => Pick()).ToArray();
            if (random.Next(4) == 0) rig.Add(TestParts.Chip(width, 0), chip, [.. inputs, power, ground]);
            else rig.Chip(chip, inputs, []);
        }
        for (var i = random.Next(0, 6); i > 0; i--)
        {
            var (a, b) = (Pick(), Anywhere());
            if (a != b) rig.Resistor(Math.Pow(10, random.Next(1, 6)), a, b);
        }
        for (var i = random.Next(0, 3); i > 0; i--)
        {
            var (a, b) = (Pick(), Anywhere());
            if (a != b) controls.Add((rig.Button(a, b), 2));
        }
        for (var i = random.Next(0, 2); i > 0; i--)
        {
            var (a, b) = (Pick(), Anywhere());
            if (a != b) rig.Led(a, b);
        }

        var engine = rig.Load((ulong)number, options);
        for (var step = 0; step < 40; step++)
        {
            engine.Advance(random.Next(1, 4000));
            var (part, positions) = controls[random.Next(controls.Count)];
            engine.SetControl(part, 0, random.Next(positions));
            if (step == 20) engine.Load(rig.Build());
        }
        Assert.Null(engine.Fault);
        // Chips woken at one instant add their reads in the order they are called.
        return ([.. reads.Order()], engine.StateFingerprint());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Every_way_of_working_them_out_gives_the_same_reads(int block)
    {
        for (var number = block * Block; number < (block + 1) * Block; number++)
        {
            var (reads, fingerprint) = Run(number, new EngineOptions());
            foreach (var (name, options) in new (string, EngineOptions)[]
                     {
                         ("ungrouped", new() { GroupNets = false }),
                         ("every net solved", new() { SolveEveryNet = true }),
                         ("ties reversed", new() { ReverseTies = true }),
                     })
            {
                var (other, print) = Run(number, options);
                Assert.True(reads.SequenceEqual(other), $"Circuit {number}, {name}: {First(reads, other)}");
                Assert.True(fingerprint == print, $"Circuit {number}, {name}: another fingerprint.");
            }
        }
    }

    private static string First(List<(long, int, int)> expected, List<(long, int, int)> actual)
    {
        var i = 0;
        while (i < expected.Count && i < actual.Count && expected[i] == actual[i]) i++;
        return $"read {i} of {expected.Count}/{actual.Count}: {(i < expected.Count ? expected[i] : default)} "
            + $"against {(i < actual.Count ? actual[i] : default)}";
    }
}
