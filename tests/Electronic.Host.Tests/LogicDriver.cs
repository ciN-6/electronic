using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Logic;
using Electronic.Host.Saves;
using Electronic.Tests;

namespace Electronic.Host.Tests;

/// <summary>Sends commands to a loop and runs its slices by hand.</summary>
/// <remarks>Brought over from LoopDriver.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class LogicDriver
{
    private readonly LogicLoop _loop;
    private long _number;

    public LogicDriver(IGameMode? mode = null)
        : this(new Playthrough(TestParts.All, mode ?? new DefaultMode()))
    {
    }

    public LogicDriver(Playthrough playthrough, Func<PlaythroughSave, Message?>? save = null) =>
        _loop = new(playthrough, Clock, () => ++Seeds, save);

    public HandClock Clock { get; } = new();

    /// <summary>How many seeds were drawn: one at each power-on.</summary>
    public ulong Seeds { get; private set; }

    /// <summary>Sends the command made with the next number.</summary>
    public long Send(Func<long, Command> command)
    {
        _loop.Send(command(++_number));
        return _number;
    }

    /// <summary>Lets real time pass, then runs slices until the logic owes nothing more.</summary>
    public void Wait(TimeSpan time)
    {
        Clock.Advance(time);
        while (_loop.RunSlice() == TimeSpan.Zero)
        {
        }
    }

    /// <summary>Runs one slice, without moving the clock.</summary>
    public TimeSpan RunSlice() => _loop.RunSlice();

    public void Switch(bool on) => Send(n => new SwitchPower(n, on));

    public Snapshot Slice()
    {
        _loop.RequestSnapshot();
        _loop.RunSlice();
        Assert.True(_loop.TryTakeSnapshot(out var snapshot));
        return snapshot;
    }

    public List<LogicEvent> Events()
    {
        var events = new List<LogicEvent>();
        while (_loop.TryTakeEvent(out var logicEvent))
            events.Add(logicEvent);

        return events;
    }

    /// <summary>A board (1), a resistor across two of its strips (2), an LED beside it (3) and a wire (4).</summary>
    public void PlaceCircuit()
    {
        Send(n => TestParts.Place(n, "board"));
        Send(n => TestParts.Place(n, "resistor", new(0, 0), new(1, 1, "a1"), new(2, 1, "a3")));
        Send(n => TestParts.Place(n, "led", new(0, 0), new(1, 1, "b3"), new(2, 1, "b4")));
        Send(n => TestParts.Wire(n, TestParts.Hole(1, "a2"), TestParts.Hole(1, "a4")));
    }
}

internal static class TestParts
{
    /// <summary>Holes a1 to f10: each column of rows a and b is one piece of metal, so is each of c to f.</summary>
    private static readonly PartData Board = Part("board", new BoardPackage(), 0, Holes());

    public static readonly IReadOnlyList<PartData> All =
    [
        Board,
        Part("resistor", new TwoLeadPackage(3), 2),
        Part("led", new TwoLeadPackage(), 2),
        Part("wire", new WirePackage(), 0),
        Part("chip", new DipPackage(4, DipWidth.Narrow), 4),
        Part("strip", new ModulePackage(2), 2),
        // A rail: its two holes are one piece of metal.
        Part("rail", new BoardPackage(), 0, [new("p1", 0, 0, 0), new("p2", 100, 0, 0)]),
    ];

    public static PartCopy Copy(string part) => new(part, PartData.StandardGradeId);

    public static PlacePart Place(long number, string part, WorkbenchPoint? position = null, params PlantedPin[] pins) =>
        new(number, Copy(part), position ?? new(0, 0), pins);

    public static AddWire Wire(long number, PlugPoint from, PlugPoint to) => new(number, Copy("wire"), from, to);

    public static PlugPoint Hole(int part, string hole) => PlugPoint.AtHole(part, hole);

    /// <summary>The four pins of a chip whose pin 1 is in row c, at a column of a board at the origin.</summary>
    public static PlantedPin[] ChipPins(int board, int column) =>
    [
        new(1, board, $"c{column}"), new(2, board, $"c{column + 1}"),
        new(3, board, $"b{column + 1}"), new(4, board, $"b{column}"),
    ];

    private static PartData Part(string id, Package package, int pins, IReadOnlyList<Hole>? holes = null) => new(
        id, package, [.. Enumerable.Range(1, pins).Select(pin => $"P{pin}")],
        [new GradeData(PartData.StandardGradeId, 1)], holes);

    // Rows a and b, then c 300 mils below b, so that a narrow DIP straddles them.
    private static Hole[] Holes() =>
    [
        .. "abcdef".SelectMany((row, r) => Enumerable.Range(1, 10).Select(column => new Hole(
            $"{row}{column}", (column - 1) * 100, r < 2 ? r * 100 : (r + 2) * 100, (r < 2 ? 0 : 10) + column))),
    ];
}

/// <summary>A game mode with a fixed number of copies of each part, which writes down what it is asked.</summary>
internal sealed class CountingMode(int copies) : IGameMode
{
    private readonly Dictionary<PartCopy, int> _left = TestParts.All.ToDictionary(part => TestParts.Copy(part.Id), _ => copies);

    public List<string> Calls { get; } = [];

    public List<CopyExchange> Exchanges { get; } = [];

    public AvailableParts Available => AvailableParts.Counted(_left);

    public static Message NoneLeft => new("test.none-left");

    public Message? Exchange(CopyExchange exchange)
    {
        Calls.Add("exchange");
        Exchanges.Add(exchange);
        if (exchange.Taken.GroupBy(copy => copy).Any(copies => _left[copies.Key] < copies.Count()))
            return NoneLeft;

        foreach (var copy in exchange.Taken)
            _left[copy]--;
        foreach (var back in exchange.GivenBack)
            _left[back.Copy]++;
        return null;
    }

    public void BuildChanged() => Calls.Add("changed");

    public void PowerChanged(bool on) => Calls.Add("power");
}
