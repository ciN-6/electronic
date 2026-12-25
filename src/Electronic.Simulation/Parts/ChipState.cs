using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;
using Electronic.Simulation.Nets;
using Electronic.Simulation.Timing;

namespace Electronic.Simulation.Parts;

/// <summary>A chip in the run: what it declared, whether it has power, and what serves its <see cref="Contract.Chips.Pins"/>.</summary>
internal sealed class ChipState : IPinDeclarations, IPinAccess
{
    private readonly Timeline _time;
    private readonly ulong _seed;
    private List<GroupState>? _declaring;

    public ChipState(PartState part, IChip chip, Timeline time, ulong seed)
    {
        Part = part;
        Chip = chip;
        _time = time;
        _seed = seed;
        Random = new SeededRandom(Noise.Hash(seed, (ulong)part.Id));
        Delayed = new(EventKind.Delay, this);
        Request = new(EventKind.Request, this);
    }

    public PartState Part { get; }
    public IChip Chip { get; }
    public SeededRandom Random { get; }
    public GroupState[] Groups { get; private set; } = [];

    // Its supply.
    public Net[] PowerNets = [], GroundNets = [];

    /// <summary>The ground it counted from in the circuit compiled before.</summary>
    public Net? FormerGround;
    public bool IsOn, IsBurnt, HasThrown;
    public int Island = -1;
    public double HighRail, LowRail;
    public readonly FaultClock Overload = new();

    // What it is to be woken for.
    public bool IsListed, IsTouched, PowerOnPending;
    public long TimeUpAt;

    /// <summary>When its delay has passed, and when the time it asked for has come.</summary>
    public ScheduledEvent Delayed { get; }
    public ScheduledEvent Request { get; }

    public long Now => _time.Now;

    public bool TimeIsUp => TimeUpAt == _time.Pass;

    public void Declare()
    {
        _declaring = [];
        try
        {
            Chip.Declare(this);
            Groups = [.. _declaring];
        }
        finally
        {
            _declaring = null;
        }
    }

    public PinGroup Group(ReadOnlySpan<int> pins, WakeOn wake = WakeOn.Never, int delay = 0)
    {
        if (_declaring is null) throw new InvalidOperationException("Pin groups are declared in Declare.");
        if (pins.Length is 0 or > IPinDeclarations.MaxPins) throw new ArgumentException($"A group has 1 to {IPinDeclarations.MaxPins} pins.", nameof(pins));
        if (wake is WakeOn.Rise or WakeOn.Fall or WakeOn.Edge && pins.Length != 1) throw new ArgumentException("An edge is of one pin.", nameof(pins));
        if (delay < 0 || (delay > 0 && wake != WakeOn.Change))
            throw new ArgumentException("A delay goes with Change and is not negative.", nameof(delay));

        var group = new GroupState { Chip = this, Wake = wake, Delay = delay };
        var states = new PinState[pins.Length];
        for (var i = 0; i < pins.Length; i++)
        {
            var data = Find(pins[i]);
            if (data.Kind is not (PinKind.Input or PinKind.Output)) throw new ArgumentException($"Pin {pins[i]} is no input or output.", nameof(pins));
            if (IsDeclared(pins[i]) || pins[..i].Contains(pins[i])) throw new ArgumentException($"Pin {pins[i]} is in a group already.", nameof(pins));
            states[i] = new PinState
            {
                Group = group,
                Index = i,
                Number = pins[i],
                IsOutput = data.Kind == PinKind.Output,
                OutputConductance = 1 / data.OutputOhms,
            };
            if (states[i].IsOutput) group.Outputs |= 1 << i;
        }
        group.Pins = states;
        _declaring.Add(group);
        return new PinGroup(_declaring.Count - 1);
    }

    private PinData Find(int number)
    {
        foreach (var pin in Part.Data.Pins)
            if (pin.Number == number)
                return pin;
        throw new ArgumentException($"The part has no pin {number}.", nameof(number));
    }

    private bool IsDeclared(int number)
    {
        foreach (var group in _declaring!)
            foreach (var pin in group.Pins)
                if (pin.Number == number)
                    return true;
        return false;
    }

    public int Read(int group)
    {
        var state = Groups[group];
        if (state.Straight && (state.Bits.Apart[state.Word] & state.Mask) == 0)
            return (int)((state.Bits.Level[state.Word] & state.Mask) >> state.Shift);

        var value = 0;
        var pins = state.Pins;
        for (var i = 0; i < pins.Length; i++)
            value |= Read(state.Bits, pins[i]) << i;
        return value;
    }

    private int Read(NetBits bits, PinState pin)
    {
        var net = pin.Net;
        if ((bits.Apart[net.Word] & net.Mask) == 0)
            return (bits.Level[net.Word] & net.Mask) != 0 ? 1 : 0;

        var thresholds = Part.Data.Thresholds;
        var level = pin.View.LevelAt(_time.Now, thresholds.LowVolts, thresholds.HighVolts);
        if (level != View.Undefined) return level;

        // Noise: from the seed, the net and the instant, so that every chip sees the same, on every net joined to this one.
        net = net.Merged;
        var noise = net.PrivatePin == 0
            ? Noise.Hash(_seed, (ulong)net.Index, (ulong)_time.Now)
            : Noise.Hash(_seed, (ulong)net.PrivatePart, (ulong)net.PrivatePin, (ulong)_time.Now);
        return (int)(noise & 1);
    }

    public bool Rose(int group) => EdgeGroup(group).RoseAt == _time.Pass;

    public bool Fell(int group) => EdgeGroup(group).FellAt == _time.Pass;

    private GroupState EdgeGroup(int group) =>
        Groups[group] is { Wake: WakeOn.Rise or WakeOn.Fall or WakeOn.Edge } state
            ? state
            : throw new InvalidOperationException("Rose and Fell are for a group declared with an edge.");

    public void Write(int group, int value, int driven, int after)
    {
        var state = Groups[group];
        ArgumentOutOfRangeException.ThrowIfLessThan(after, 1);
        var width = (int)((1u << state.Pins.Length) - 1);
        driven &= width;
        value &= driven;
        if ((driven & ~state.Outputs) != 0) throw new InvalidOperationException("A pin that is not an output cannot be driven.");

        if (!state.Landing.IsPending && value == state.Value && driven == state.Driven) return;
        state.PendingValue = value;
        state.PendingDriven = driven;
        _time.Events.Schedule(state.Landing, Timeline.After(_time.Now, after));
    }

    public void WakeIn(long nanoseconds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(nanoseconds, 1);
        _time.Events.Schedule(Request, Timeline.After(_time.Now, nanoseconds));
    }

    public int Control(int index) =>
        (uint)index < (uint)Part.Controls.Length
            ? Part.Controls[index]
            : throw new ArgumentOutOfRangeException(nameof(index), index, "The part has no such control.");

    /// <summary>Drops what it drives, what it was to write and what it was to be woken for.</summary>
    public void Reset()
    {
        for (var i = 0; i < Groups.Length; i++)
        {
            _time.Events.Cancel(Groups[i].Landing);
            Groups[i].Reset();
            Groups[i].LastChange = long.MinValue / 2;
            Groups[i].RoseAt = Groups[i].FellAt = 0;
        }
        _time.Events.Cancel(Delayed);
        _time.Events.Cancel(Request);
        PowerOnPending = false;
        TimeUpAt = 0;
    }
}
