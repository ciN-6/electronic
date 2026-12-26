using System.Globalization;
using System.Text.RegularExpressions;
using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Logic;

namespace Electronic.Integration.Tests;

/// <summary>A part of the build.</summary>
/// <param name="Holes">Where its first pin goes, then its second for a part with two leads; none for one that lies loose.</param>
/// <param name="At">For a loose part, where its origin lies.</param>
internal sealed record PartStep(string Name, PartCopy Copy, IReadOnlyList<string> Holes, WorkbenchPoint At);

/// <summary>A wire of the build. An end is a hole of the breadboard, or a pin of a loose part: <c>power.1</c>.</summary>
internal sealed record WireStep(string From, string To);

/// <summary>
/// The build of the first slice: a W65C02S whose data bus is held at <c>NOP</c> (<c>$EA</c>) by resistors, with an LED and its
/// resistor on A0, A1 and A2, that count in binary at the pace of the clock. It is described here once, for the tests that
/// place it by commands or by gestures, for the allocation guard and for the benchmark.
/// </summary>
internal static class NopBuild
{
    /// <summary>The breadboard's origin: the first column, and the top plus rail.</summary>
    public static readonly WorkbenchPoint BoardAt = new(100, 1800);

    /// <summary>The LEDs, A0 first.</summary>
    public static readonly IReadOnlyList<string> Leds = ["led-a0", "led-a1", "led-a2"];

    /// <summary>The clock module at the grade that reaches 500 Hz.</summary>
    public static readonly PartCopy ClockModule = new("clock-module", "fast");

    /// <summary>The clock module at the grade the trial tech sells, which its explanation describes.</summary>
    public static readonly PartCopy SlowClock = new("clock-module", "slow");

    /// <summary>How many jumper wires the explanation of the trial tech, given as its source, says to buy.</summary>
    public static int WiresToBuy(string explanation) =>
        int.Parse(Regex.Match(explanation, @"(\d+) \[jumper wires\]").Groups[1].Value, CultureInfo.InvariantCulture);

    /// <summary>The parts in the order they are placed, the breadboard first: a part has its rank, from 1, for id.</summary>
    /// <param name="clock">What gives the clock: any module with the pins of the clock module, GND, +5V and CLK.</param>
    /// <param name="bareA0">Whether a wire takes the place of the resistor of the LED on A0.</param>
    public static IReadOnlyList<PartStep> Parts(PartCopy clock, bool bareA0 = false)
    {
        // Pins 1 to 20 of the processor are in row g, columns 10 to 29; pins 21 to 40 in row c, columns 29 back to 10.
        List<PartStep> parts =
        [
            new("board", Copy("breadboard"), [], BoardAt),
            new("power", Copy("power-module"), [], new(400, 1300)),
            new("clock", clock, [], new(1600, 1300)),
            new("processor", Copy("w65c02s"), ["g10"], BoardAt),
            new("reset", Copy("push-button"), ["f3"], BoardAt),
            // $EA is 1110 1010, from D7 to D0.
            TwoLeads("d0", "resistor-1k", "a17", "tn13"),
            TwoLeads("d1", "resistor-1k", "a18", "tp14"),
            TwoLeads("d2", "resistor-1k", "a19", "tn15"),
            TwoLeads("d3", "resistor-1k", "a20", "tp15"),
            TwoLeads("d4", "resistor-1k", "a21", "tn16"),
            TwoLeads("d5", "resistor-1k", "a22", "tp17"),
            TwoLeads("d6", "resistor-1k", "a23", "tp18"),
            TwoLeads("d7", "resistor-1k", "a24", "tp19"),
            TwoLeads("resb", "resistor-1k", "a10", "tp7"),
            // A2 on the left, so that they read as a binary number.
            TwoLeads("led-a2", "led-red", "h35", "h38"),
            TwoLeads("led-a1", "led-red", "h42", "h45"),
            TwoLeads("led-a0", "led-red", "h49", "h52"),
            TwoLeads("a2", "resistor-220", "j38", "bn30"),
            TwoLeads("a1", "resistor-220", "j45", "bn36"),
        ];
        if (!bareA0)
            parts.Add(TwoLeads("a0", "resistor-220", "j52", "bn42"));
        return parts;

        static PartCopy Copy(string id) => new(id, PartData.StandardGradeId);

        static PartStep TwoLeads(string name, string id, string first, string second) => new(name, Copy(id), [first, second], BoardAt);
    }

    public static IReadOnlyList<WireStep> Wires(bool bareA0 = false)
    {
        List<WireStep> wires =
        [
            // The supply, and both pairs of rails.
            new("power.1", "tp1"), new("power.2", "tn1"), new("tp49", "bp49"), new("tn50", "bn50"),
            // The clock module: GND, +5V, and CLK to PHI2.
            new("clock.1", "tn4"), new("clock.2", "tp4"), new("clock.3", "a13"),
            // VDD and VSS.
            new("i17", "bp13"), new("a29", "tn23"),
            // RDY, IRQB, NMIB, SOB and BE held high.
            new("i11", "bp8"), new("i13", "bp10"), new("i15", "bp11"), new("a12", "tp9"), new("a14", "tp10"),
            // RESB, held high by its resistor, to one side of the button, and the other side to ground.
            new("b10", "b3"), new("b4", "tn2"),
            // A0, A1 and A2 to their LEDs.
            new("i18", "i49"), new("i19", "i42"), new("i20", "i35"),
        ];
        if (bareA0)
            wires.Add(new("j52", "bn42"));
        return wires;
    }

    public static int IdOf(IReadOnlyList<PartStep> parts, string name) => parts.Select(part => part.Name).ToList().IndexOf(name) + 1;

    /// <summary>The commands that place the whole build on an empty workbench.</summary>
    public static IEnumerable<Command> Commands(IReadOnlyCollection<PartData> known, PartCopy clock, bool bareA0 = false) =>
        Commands(known, Parts(clock, bareA0), Wires(bareA0));

    /// <summary>The same for a variant of the build, its breadboard first.</summary>
    public static IEnumerable<Command> Commands(
        IReadOnlyCollection<PartData> known, IReadOnlyList<PartStep> parts, IReadOnlyList<WireStep> wires)
    {
        var board = known.Single(part => part.Id == parts[0].Copy.PartId);
        var number = 0L;
        foreach (var part in parts)
        {
            var (position, pins) = Planted(known.Single(each => each.Id == part.Copy.PartId), part, board);
            yield return new PlacePart(++number, part.Copy, position, pins);
        }

        foreach (var wire in wires)
            yield return new AddWire(++number, new("wire", PartData.StandardGradeId), End(wire.From), End(wire.To));

        PlugPoint End(string end) => end.Split('.') is [var part, var pin]
            ? PlugPoint.AtPin(IdOf(parts, part), int.Parse(pin, CultureInfo.InvariantCulture))
            : PlugPoint.AtHole(1, end);
    }

    /// <summary>Where a part of the build lies, and each of its pins in a hole of the breadboard.</summary>
    private static (WorkbenchPoint Position, PlantedPin[] Pins) Planted(PartData data, PartStep part, PartData board)
    {
        if (part.Holes.Count == 0)
            return (part.At, []);

        var first = board.FindHole(part.Holes[0])!;
        WorkbenchPoint position = new(BoardAt.X + first.X, BoardAt.Y + first.Y);
        if (part.Holes.Count == 2)
            return (position, [new(1, 1, part.Holes[0]), new(2, 1, part.Holes[1])]);

        return (position,
        [
            .. PinLayout.Offsets(data.Package).Select((offset, i) => new PlantedPin(
                i + 1, 1, board.Holes.Single(hole => hole.X == first.X + offset.X && hole.Y == first.Y + offset.Y).Name)),
        ]);
    }
}
