using Electronic.Contract;
using Electronic.Host;

namespace Electronic.App.Tests;

/// <summary>Parts written in code, and their texts: a small breadboard and one part of each package.</summary>
internal static class TestParts
{
    public const int Columns = 30;

    public static PartData Board { get; } = new(
        "board", new BoardPackage(), [], [new("standard", 1m)], Holes());

    public static PartData Wire { get; } = new("wire", new WirePackage(), [], [new("standard", 0m)]);

    public static PartData Resistor { get; } = new("resistor", new TwoLeadPackage(6), ["1", "2"], [new("standard", 0m)]);

    public static PartData Led { get; } = new("led", new TwoLeadPackage(4), ["A", "K"], [new("standard", 0m)]);

    public static PartData Chip { get; } = new(
        "chip", new DipPackage(8, DipWidth.Narrow), ["CS", "DI", "DO", "GND", "CLK", "HLD", "WP", "VCC"], [new("standard", 0m)]);

    public static PartData Module { get; } = new("module", new ModulePackage(3), ["VCC", "OUT", "GND"], [new("standard", 0m)]);

    public static PartData Clock { get; } = new(
        "clock", new ModulePackage(1), ["OUT"], [new("slow", 1m), new("fast", 2m)]);

    public static PartData Broken { get; } = new(
        "broken", new TwoLeadPackage(), ["1", "2"], [new("standard", 0m)], part: new Throwing());

    public static IReadOnlyList<PartData> All { get; } = [Board, Wire, Resistor, Led, Chip, Module, Clock, Broken];

    public static IReadOnlyDictionary<string, string> Texts { get; } = new Dictionary<string, string>
    {
        ["part.board"] = "Board",
        ["part.wire"] = "Wire",
        ["part.resistor"] = "Resistor",
        ["part.led"] = "LED",
        ["part.chip"] = "Chip",
        ["part.module"] = "Module",
        ["part.clock"] = "Clock",
        ["part.clock.grade.slow"] = "Slow",
        ["part.clock.grade.fast"] = "Fast",
        ["part.broken"] = "Broken",
        ["refused.none-left"] = "No copy is left.",
    };

    public static Playthrough Playthrough(IGameMode? mode = null) => new(All, mode ?? new DefaultMode());

    // Rows a to e, then f to j across a groove a narrow DIP straddles, and a plus rail above.
    private static List<Hole> Holes()
    {
        var holes = new List<Hole>();
        for (var column = 0; column < Columns; column++)
        {
            holes.Add(new($"tp{column + 1}", column * 100, 0, 0));
            for (var row = 0; row < 10; row++)
            {
                var y = row < 5 ? 300 + row * 100 : 1000 + (row - 5) * 100;
                holes.Add(new($"{"abcdefghij"[row]}{column + 1}", column * 100, y, 1 + column * 2 + row / 5));
            }
        }

        return holes;
    }
}

/// <summary>A drawing that fails.</summary>
internal sealed class Throwing : IPart
{
    public void Draw(IPainter painter) => throw new InvalidOperationException("no ink");
}

/// <summary>A mode that hands out as many copies as told, of any part; then none.</summary>
internal sealed class CountedMode(int copies) : IGameMode
{
    private int _left = copies;

    public AvailableParts Available => AvailableParts.Counted([]);

    public Message? Exchange(CopyExchange exchange)
    {
        if (exchange.Taken.Count > _left)
            return new("refused.none-left");
        _left += exchange.GivenBack.Count - exchange.Taken.Count;
        return null;
    }

    public void BuildChanged()
    {
    }

    public void PowerChanged(bool on)
    {
    }
}

/// <summary>A mode that fails when told of a change.</summary>
internal sealed class FailingMode : IGameMode
{
    public AvailableParts Available => AvailableParts.NoLimit;

    public Message? Exchange(CopyExchange exchange) => null;

    public void BuildChanged() => throw new InvalidOperationException("lost count");

    public void PowerChanged(bool on)
    {
    }
}
