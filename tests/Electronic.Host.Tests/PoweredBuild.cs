using Electronic.Contract;
using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;
using Electronic.Host.Builds;
using Electronic.Host.Logic;

namespace Electronic.Host.Tests;

/// <summary>
/// Parts that run, all modules left loose and wired pin to pin. A lamp on a cell shines at half; a weak one burns out after
/// about 0.1 s.
/// </summary>
internal sealed class PoweredBuild
{
    private readonly TickerPart _ticker = new();

    public PoweredBuild(IGameMode? mode = null, string? tickerMod = "chips")
    {
        List<PartData> parts =
        [
            .. TestParts.All,
            Module("cell", 2, new() { Pins = Passive(2), Supplies = [new(1, 2, 5)] }),
            Module("big-cell", 2, new() { Pins = Passive(2), Supplies = [new(1, 2, 9)] }),
            Module("two-cells", 4, new() { Pins = Passive(4), Supplies = [new(1, 2, 5), new(3, 4, 5)] }),
            Module("lamp", 2, Lamp(300)),
            Module("weak-lamp", 2, Lamp(10)),
            Module(
                "ticker", 3,
                new()
                {
                    Pins = [new(1, PinKind.Power), new(2, PinKind.Ground), new(3, PinKind.Output)],
                    Power = new(4.5, 5.5),
                    ControlCount = 1,
                },
                [Control("speed", ControlKind.Selector, 4)], _ticker,
                new GradeData("slow", 1) { OpenPositions = new Dictionary<string, int> { ["speed"] = 2 } }),
            Module("no-power", 1, new() { Pins = Passive(1) }, part: _ticker),
            Module(
                "switch", 2,
                new() { Pins = Passive(2), ControlCount = 1, Contacts = [new(1, 2, 0)] },
                [Control("lever", ControlKind.Switch)]),
        ];
        Playthrough = new(
            parts, mode ?? new DefaultMode(),
            partMods: tickerMod is null ? null : new Dictionary<string, string> { ["ticker"] = tickerMod });
        Driver = new(Playthrough);
    }

    public Playthrough Playthrough { get; }

    public LogicDriver Driver { get; }

    /// <summary>Every chip made, the first made first.</summary>
    public List<Ticker> Chips => _ticker.Made;

    public TickerPart Code => _ticker;

    /// <summary>Places a loose module; its id is the next one.</summary>
    public void Place(string part, string grade = PartData.StandardGradeId) =>
        Driver.Send(n => new PlacePart(n, new(part, grade), new(0, 0), []));

    public void Wire(int from, int fromPin, int to, int toPin) =>
        Driver.Send(n => TestParts.Wire(n, PlugPoint.AtPin(from, fromPin), PlugPoint.AtPin(to, toPin)));

    public void Set(int id, int control, int value) => Driver.Send(n => new SetControl(n, id, control, value));

    /// <summary>A cell (1) and a part (2) fed by it, from its pins 1 and 2; the wires are 3 and 4.</summary>
    public void Fed(string part, string cell = "cell", string grade = PartData.StandardGradeId)
    {
        Place(cell);
        Place(part, grade);
        Wire(1, 1, 2, 1);
        Wire(1, 2, 2, 2);
    }

    private static List<PinData> Passive(int count) => [.. Enumerable.Range(1, count).Select(n => new PinData(n, PinKind.Passive))];

    private static ElectricalData Lamp(double ohms) => new()
    {
        Pins = Passive(2),
        OneWayElements = [new(1, 2, 2, ohms) { MaxAmperes = 0.03, Light = new(0.001, 0.02) }],
    };

    private static ControlData Control(string id, ControlKind kind, int positions = 2) =>
        new(id, kind, new(0, 0, 100, 100), positions);

    private static PartData Module(
        string id, int pins, ElectricalData electrical, IReadOnlyList<ControlData>? controls = null, IPart? part = null,
        params GradeData[] grades) => new(
            id, new ModulePackage(pins), [.. Enumerable.Range(1, pins).Select(n => $"P{n}")],
            [new GradeData(PartData.StandardGradeId, 1), .. grades], part: part, electrical: electrical, controls: controls);
}

internal sealed class TickerPart : IPart
{
    public List<Ticker> Made { get; } = [];

    /// <summary>Where its code throws: <c>CreateChip</c>, <c>Declare</c> or <c>Wake</c>.</summary>
    public string? Throws { get; set; }

    /// <summary>Whether it gives the chip it gave already.</summary>
    public bool GivesTheSame { get; set; }

    public IChip? CreateChip()
    {
        if (Throws == nameof(CreateChip))
            throw new InvalidOperationException("no chip");
        if (!GivesTheSame || Made.Count == 0)
            Made.Add(new(this));
        return Made[^1];
    }

    public void Draw(IPainter painter)
    {
    }
}

/// <summary>A chip woken every millisecond, which drives its output and counts.</summary>
internal sealed class Ticker(TickerPart part) : IChip
{
    public const long Period = 1_000_000;

    private PinGroup _out;

    public int PowerOns { get; private set; }

    public int Ticks { get; private set; }

    public int Speed { get; private set; }

    public int FirstRandom { get; private set; }

    public void Declare(IPinDeclarations pins)
    {
        if (part.Throws == nameof(Declare))
            throw new InvalidOperationException("no pins");
        _out = pins.Group([3]);
    }

    public void PowerOn(in Pins pins)
    {
        PowerOns++;
        FirstRandom = pins.Random.NextInt32(1_000_000);
        pins.WakeIn(Period);
    }

    public void Wake(in Pins pins)
    {
        if (part.Throws == nameof(Wake))
            throw new InvalidOperationException("broken");
        Speed = pins.Control(0);
        pins.Write(_out, 1);
        if (!pins.TimeIsUp)
            return;
        Ticks++;
        pins.WakeIn(Period);
    }
}

/// <summary>A game mode with no limit, which writes down what it is asked and told.</summary>
internal sealed class RecordingMode : IGameMode
{
    public List<string> Calls { get; } = [];

    public List<bool> Power { get; } = [];

    public List<CopyExchange> Exchanges { get; } = [];

    public bool ThrowsOnPower { get; set; }

    public AvailableParts Available => AvailableParts.NoLimit;

    public Message? Exchange(CopyExchange exchange)
    {
        Calls.Add("exchange");
        Exchanges.Add(exchange);
        return null;
    }

    public void BuildChanged() => Calls.Add("changed");

    public void PowerChanged(bool on)
    {
        if (ThrowsOnPower)
            throw new InvalidOperationException("no power");
        Calls.Add("power");
        Power.Add(on);
    }
}
