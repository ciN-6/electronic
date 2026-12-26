using Electronic.App;
using Electronic.Contract;
using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;
using Electronic.Contract.Panels;
using Electronic.Host;
using Electronic.Host.Logic;
using Electronic.Host.Mods;
using Electronic.Host.Saves;
using Electronic.Tests;

namespace Electronic.Integration.Tests;

/// <summary>The <see cref="NopBuild"/> with the mods the program ships, on a logic whose slices the caller runs.</summary>
internal sealed class NopRun
{
    private readonly HandClock _clock = new();
    private readonly LogicLoop _loop;
    private readonly IReadOnlyList<PartStep> _parts;
    private long _number = 1000;

    /// <param name="clock">What gives the clock, <see cref="NopBuild.ClockModule"/> or <see cref="FastClock.Copy"/>.</param>
    public NopRun(PartCopy clock, bool bareA0 = false)
        : this(WithFastClock(), clock, bareA0)
    {
        Place(clock, bareA0);
    }

    /// <summary>On a playthrough as it is: what its workbench holds is the NOP build, or nothing yet.</summary>
    /// <param name="save">What writes it, for one that has a file.</param>
    public NopRun(
        Playthrough playthrough, PartCopy clock, bool bareA0 = false, Func<PlaythroughSave, Message?>? save = null)
    {
        Playthrough = playthrough;
        _parts = NopBuild.Parts(clock, bareA0);
        _loop = new(playthrough, _clock, seeds: () => 66, save);
    }

    public Playthrough Playthrough { get; }

    /// <summary>One that is saved, its workbench empty: the disk is not touched.</summary>
    public static NopRun Saved()
    {
        var empty = new PlaythroughSave(
            "0.0.0", "NOP", default, null, [], [],
            [new(SavedWorkbench.MainId, null, 1, [], [])], new Dictionary<string, SavedState>());
        var run = new NopRun(
            Playthrough.Start(LoadShipped(), empty).Playthrough!, NopBuild.ClockModule, save: _ => null);
        run.Place(NopBuild.ClockModule);
        return run;
    }

    public void Place(PartCopy clock, bool bareA0 = false)
    {
        foreach (var command in NopBuild.Commands(Playthrough.Parts, clock, bareA0))
            _loop.Send(command);
        _loop.RunSlice();
        foreach (var logicEvent in Events())
            if (logicEvent is not CommandDone)
                throw new InvalidOperationException($"The build was not placed: {logicEvent}");
    }

    // The Sandbox, not the Career, which only places what was bought and does not know the fast clock.
    private static Playthrough WithFastClock()
    {
        var mods = LoadShipped();
        var shipped = Playthrough.From(mods);
        var sandbox = mods.Items(HostPoints.GameModes).Single(mode => mode.Id == "sandbox").Item.Class.Create();
        return new([.. shipped.Parts, FastClock.Data], sandbox, "sandbox", shipped.PartMods);
    }

    public static LoadedMods LoadShipped() => ModLoader.Load(
        new(Path.Combine(ProgramOutput.Folder, "mods"), Path.Combine(ProgramOutput.Folder, "no-mods"))
        {
            Program = new AppRegistration(),
            PanelsContract = typeof(IPanel).Assembly,
        });

    public int IdOf(string name) => NopBuild.IdOf(_parts, name);

    public void Switch(bool on) => Do(new SwitchPower(++_number, on));

    public void Set(string part, int control, int value) => Do(new SetControl(++_number, IdOf(part), control, value));

    /// <summary>Applies a command now, between two slices.</summary>
    public void Do(Command command)
    {
        _loop.Send(command);
        _loop.RunSlice();
    }

    /// <summary>Runs this much simulated time, slice by slice. It allocates nothing of its own.</summary>
    public void Advance(TimeSpan time)
    {
        var slice = TimeSpan.FromMilliseconds(4);
        for (var left = time; left > TimeSpan.Zero; left -= slice)
        {
            _clock.Advance(left < slice ? left : slice);
            while (_loop.RunSlice() == TimeSpan.Zero)
            {
            }
        }
    }

    public Snapshot Look()
    {
        _loop.RequestSnapshot();
        _loop.RunSlice();
        return _loop.TryTakeSnapshot(out var snapshot) ? snapshot : throw new InvalidOperationException("No snapshot.");
    }

    /// <summary>The number the LEDs show, a LED lit for more than half the time since the last look counting as 1.</summary>
    public int Count()
    {
        var elements = Look().Run!.Elements;
        var count = 0;
        for (var bit = 0; bit < NopBuild.Leds.Count; bit++)
            count |= elements[IdOf(NopBuild.Leds[bit])][0].Brightness > 0.5 ? 1 << bit : 0;
        return count;
    }

    public List<LogicEvent> Events()
    {
        var events = new List<LogicEvent>();
        while (_loop.TryTakeEvent(out var logicEvent))
            events.Add(logicEvent);
        return events;
    }
}

/// <summary>
/// A clock at 1 MHz with the pins of the clock module, which stops at 500 Hz: for the measures alone, no mod brings it.
/// </summary>
internal sealed class FastClock : IPart, IChip
{
    private const int HalfPeriod = 500;

    private PinGroup _clk;
    private int _level;

    public static PartData Data { get; } = new(
        "fast-clock", new ModulePackage(3), ["GND", "+5V", "CLK"], [new(PartData.StandardGradeId, 0)], part: new FastClock(),
        electrical: new()
        {
            Pins = [new(1, PinKind.Ground), new(2, PinKind.Power), new(3, PinKind.Output)],
            Power = new(4.5, 5.5),
        });

    public static PartCopy Copy { get; } = new(Data.Id, PartData.StandardGradeId);

    public IChip CreateChip() => new FastClock();

    public void Draw(IPainter painter)
    {
    }

    public void Declare(IPinDeclarations pins) => _clk = pins.Group([3]);

    public void Wake(in Pins pins)
    {
        pins.Write(_clk, _level ^= 1);
        pins.WakeIn(HalfPeriod);
    }
}
