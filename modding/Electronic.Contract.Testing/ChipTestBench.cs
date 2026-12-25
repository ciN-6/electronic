using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;

namespace Electronic.Contract.Testing;

/// <summary>
/// The part test bench: one chip, its pins driven from outside by the test, its outputs read back, simulated time advanced
/// by the test. There are no nets, resistors, LEDs or supplies: each pin stands alone, and the chip is powered from
/// construction until <see cref="PowerOff"/>. A chip meets the rules it meets in the program.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Drive(int, int)"/>, <see cref="Release"/> and <see cref="SetControl"/> act at <see cref="Now"/> and wake the chip
/// before they return, if it is due then. Only <see cref="Advance"/> moves time: a write of the chip lands at least 1 ns
/// after it, so a test advances to see it. At an instant where <see cref="Advance"/> has already woken the chip, they act
/// after that wake and wake it again, whereas the program applies every change of an instant before it wakes.
/// </para>
/// <para>
/// A pin the test drives takes its level whatever the chip drives. A pin let go keeps its level for 5 µs, then is
/// undefined, as one never driven: the chip reads noise there, from the seed, the pin and the instant.
/// </para>
/// <para>
/// An exception of the chip comes out of the bench call that ran it. After construction nothing allocates, so that a test
/// can check that a chip does not either.
/// </para>
/// </remarks>
public sealed class ChipTestBench : IPinDeclarations, IPinAccess
{
    private const long KeptNanoseconds = 5000;
    private const long Never = long.MaxValue;
    private const int None = -1;

    private struct Pin
    {
        public int Number;
        public PinKind Kind;
        public int Group;
        /// <summary>What the test and the chip drive it to: 0, 1 or <see cref="None"/>.</summary>
        public int Outside, Chip;
        /// <summary>The last defined level, and when it was let go.</summary>
        public int Last;
        public long ReleasedAt;

        public readonly int Driven => Outside != None ? Outside : Chip;
    }

    private struct Group
    {
        public int[] Pins;
        public WakeOn Wake;
        public int Delay;
        public long ChangedAt, EdgeAt, WriteAt;
        public bool Rising;
        public int Value, Mask;
    }

    private readonly IChip _chip;
    private readonly ulong _seed;
    private readonly SeededRandom _random;
    private readonly Dictionary<int, int> _indexOfNumber = [];
    private readonly Pin[] _pins;
    private readonly List<Group> _declared = [];
    private readonly Group[] _groups;
    private readonly int[] _controls;

    private bool _declaring, _powered, _timeIsUp, _changed, _edgeWake;
    private long _changeDue = Never, _timeDue = Never;

    /// <summary>Declares the chip, then powers it on at time 0.</summary>
    /// <param name="chip">The chip under test.</param>
    /// <param name="data">The part's data. Only its pins and how many controls it has count.</param>
    /// <param name="seed">The seed of the noise and of the chip's random source.</param>
    /// <param name="controls">
    /// Where the controls are set at first, by rank: one value for each of <see cref="ElectricalData.ControlCount"/>, or none,
    /// for all at 0.
    /// </param>
    /// <exception cref="ArgumentException">The part has another number of controls.</exception>
    public ChipTestBench(IChip chip, ElectricalData data, ulong seed = 1, params ReadOnlySpan<int> controls)
    {
        ArgumentNullException.ThrowIfNull(chip);
        ArgumentNullException.ThrowIfNull(data);
        _chip = chip;
        _seed = seed;
        _random = new SeededRandom(seed);

        _pins = new Pin[data.Pins.Count];
        for (var i = 0; i < _pins.Length; i++)
        {
            var pin = data.Pins[i];
            _indexOfNumber.Add(pin.Number, i);
            _pins[i] = new Pin { Number = pin.Number, Kind = pin.Kind, Group = None, Outside = None, Chip = None, Last = None };
        }

        if (controls.Length != 0 && controls.Length != data.ControlCount)
            throw new ArgumentException($"The part has {data.ControlCount} controls, {controls.Length} values given.", nameof(controls));
        _controls = new int[data.ControlCount];
        controls.CopyTo(_controls);

        _declaring = true;
        chip.Declare(this);
        _declaring = false;
        _groups = [.. _declared];

        PowerOn();
    }

    /// <summary>The simulated time, in nanoseconds.</summary>
    public long Now { get; private set; }

    /// <summary>Holds a pin at 0 or 1 from outside, until it is driven otherwise or released.</summary>
    /// <exception cref="ArgumentException">The part has no such pin.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The level is neither 0 nor 1.</exception>
    public void Drive(int pin, int level)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, 1);
        var index = IndexOf(pin);
        Set(index, level, _pins[index].Chip);
        WakeIfDue();
    }

    /// <summary>Holds several pins at the bits of a number, the first pin the least significant, as one change.</summary>
    /// <exception cref="ArgumentException">The part has no such pin, or more than 31 are given.</exception>
    public void Drive(ReadOnlySpan<int> pins, int value)
    {
        CheckPins(pins);
        for (var i = 0; i < pins.Length; i++)
        {
            var index = IndexOf(pins[i]);
            Set(index, (value >> i) & 1, _pins[index].Chip);
        }
        WakeIfDue();
    }

    /// <summary>Lets go of pins, as one change. What the chip drives on them shows again.</summary>
    /// <exception cref="ArgumentException">The part has no such pin, or more than 31 are given.</exception>
    public void Release(params ReadOnlySpan<int> pins)
    {
        CheckPins(pins);
        foreach (var number in pins)
        {
            var index = IndexOf(number);
            Set(index, None, _pins[index].Chip);
        }
        WakeIfDue();
    }

    /// <summary>The levels of pins as one number, the first pin the least significant bit.</summary>
    /// <exception cref="ArgumentException">The part has no such pin, or more than 31 are given.</exception>
    /// <exception cref="InvalidOperationException">A pin is undefined.</exception>
    public int Read(params ReadOnlySpan<int> pins)
    {
        CheckPins(pins);
        var value = 0;
        for (var i = 0; i < pins.Length; i++)
        {
            var level = LevelAt(IndexOf(pins[i]));
            if (level == None)
                throw new InvalidOperationException($"Pin {pins[i]} is undefined at {Now} ns.");
            value |= level << i;
        }
        return value;
    }

    /// <summary>The level of a pin, whoever drives it.</summary>
    /// <exception cref="ArgumentException">The part has no such pin.</exception>
    public PinLevel Level(int pin) => LevelAt(IndexOf(pin)) switch
    {
        0 => PinLevel.Low,
        1 => PinLevel.High,
        _ => PinLevel.Undefined,
    };

    /// <summary>Whether the chip drives the pin, even while the test holds it.</summary>
    /// <exception cref="ArgumentException">The part has no such pin.</exception>
    public bool IsDriven(int pin) => _pins[IndexOf(pin)].Chip != None;

    /// <summary>Operates a control. A new value wakes the chip at once; the same one does nothing.</summary>
    /// <param name="control">Its rank among the controls of the part.</param>
    /// <param name="value">Where to set it; the bench takes any value.</param>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such control.</exception>
    public void SetControl(int control, int value)
    {
        CheckControl(control);
        if (_controls[control] == value) return;

        _controls[control] = value;
        if (_powered)
            Wake();
    }

    /// <summary>
    /// Cuts the power: the chip's outputs are released, what it had pending is dropped and it is no longer woken. The test
    /// can still drive the pins. Nothing happens if the power is off.
    /// </summary>
    public void PowerOff()
    {
        if (!_powered) return;

        _powered = false;
        for (var i = 0; i < _pins.Length; i++)
            Set(i, _pins[i].Outside, None);
        for (var g = 0; g < _groups.Length; g++)
            _groups[g].WriteAt = Never;
        _changeDue = _timeDue = Never;
    }

    /// <summary>
    /// Gives the power back: <see cref="IChip.PowerOn"/> then <see cref="IChip.Wake"/>, at this instant. Nothing happens if
    /// the power is on. The constructor does it once.
    /// </summary>
    public void PowerOn()
    {
        if (_powered) return;

        _powered = true;
        // A pin with no level now has none to make an edge from.
        for (var i = 0; i < _pins.Length; i++)
        {
            if (LevelAt(i) == None)
                _pins[i].Last = None;
        }
        for (var g = 0; g < _groups.Length; g++)
            _groups[g].ChangedAt = _groups[g].EdgeAt = None;

        var pins = new Pins(this);
        _chip.PowerOn(in pins);
        Wake();
    }

    /// <summary>
    /// Advances simulated time, landing the chip's writes and waking it at each instant where something is due, the last one
    /// included.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The time is negative.</exception>
    public void Advance(long nanoseconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nanoseconds);

        // Time stops short of never, as in the program.
        var target = Math.Min(After(Now, nanoseconds), Never - 1);
        while (true)
        {
            var next = Math.Min(_changeDue, _timeDue);
            foreach (ref readonly var group in _groups.AsSpan())
                next = Math.Min(next, group.WriteAt);
            if (next > target) break;

            Now = next;
            // Every change of the instant lands before the chip is woken.
            for (var g = 0; g < _groups.Length; g++)
            {
                if (_groups[g].WriteAt == Now)
                    Land(g);
            }
            WakeIfDue();
        }
        Now = target;
    }

    private static long After(long time, long nanoseconds) => time < Never - nanoseconds ? time + nanoseconds : Never;

    private void Land(int g)
    {
        var group = _groups[g];
        _groups[g].WriteAt = Never;
        for (var bit = 0; bit < group.Pins.Length; bit++)
        {
            var index = group.Pins[bit];
            var level = ((group.Mask >> bit) & 1) != 0 ? (group.Value >> bit) & 1 : None;
            Set(index, _pins[index].Outside, level);
        }
    }

    /// <summary>Changes what drives a pin, and notes the change or the edge it makes.</summary>
    private void Set(int index, int outside, int chip)
    {
        ref var pin = ref _pins[index];
        var before = LevelAt(index);
        var wasDriven = pin.Driven != None;
        pin.Outside = outside;
        pin.Chip = chip;

        var level = pin.Driven;
        if (level == None)
        {
            if (wasDriven)
                pin.ReleasedAt = Now;
            return;
        }

        var edge = pin.Last != None && pin.Last != level;
        pin.Last = level;
        if (level == before || !_powered || pin.Group == None) return;

        ref var group = ref _groups[pin.Group];
        if (group.Wake == WakeOn.Change)
        {
            group.ChangedAt = Now;
            _changed = true;
        }
        else if (edge && group.Wake != WakeOn.Never)
        {
            group.EdgeAt = Now;
            group.Rising = level == 1;
            _edgeWake |= group.Wake == WakeOn.Edge || group.Wake == (level == 1 ? WakeOn.Rise : WakeOn.Fall);
        }
    }

    private void WakeIfDue()
    {
        if (!_powered) return;

        if (_changed)
        {
            // Once every group has held still for its own delay.
            _changed = false;
            _changeDue = 0;
            foreach (ref readonly var group in _groups.AsSpan())
            {
                if (group.Wake == WakeOn.Change && group.ChangedAt != None)
                    _changeDue = Math.Max(_changeDue, After(group.ChangedAt, group.Delay));
            }
        }

        var due = _edgeWake;
        _edgeWake = false;
        if (_changeDue == Now)
        {
            _changeDue = Never;
            due = true;
        }
        if (_timeDue == Now)
        {
            _timeDue = Never;
            _timeIsUp = due = true;
        }
        if (due)
            Wake();
    }

    private void Wake()
    {
        var pins = new Pins(this);
        try
        {
            _chip.Wake(in pins);
        }
        finally
        {
            // An edge and a time that is up are told once.
            _timeIsUp = false;
            for (var g = 0; g < _groups.Length; g++)
                _groups[g].EdgeAt = None;
        }
    }

    private int LevelAt(int index)
    {
        ref readonly var pin = ref _pins[index];
        if (pin.Driven != None) return pin.Driven;
        return pin.Last != None && Now - pin.ReleasedAt < KeptNanoseconds ? pin.Last : None;
    }

    /// <summary>A bit that depends on the seed, the pin and the instant only, not on how often it is asked for.</summary>
    private int Noise(int number)
    {
        var x = Mix(Mix(Mix(_seed) ^ (ulong)number) ^ (ulong)Now);
        return (int)(x >> 63);

        static ulong Mix(ulong value)
        {
            var z = value + 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    private int IndexOf(int number) =>
        _indexOfNumber.TryGetValue(number, out var index) ? index : throw new ArgumentException($"The part has no pin {number}.");

    /// <summary>Refuses the whole call before any pin of it changes.</summary>
    private void CheckPins(ReadOnlySpan<int> pins)
    {
        if (pins.Length > IPinDeclarations.MaxPins)
            throw new ArgumentException($"{IPinDeclarations.MaxPins} pins at most make one number.", nameof(pins));
        foreach (var number in pins)
            IndexOf(number);
    }

    private void CheckControl(int control)
    {
        if ((uint)control >= (uint)_controls.Length)
            throw new ArgumentOutOfRangeException(nameof(control), control, $"The part has {_controls.Length} controls.");
    }

    PinGroup IPinDeclarations.Group(ReadOnlySpan<int> pins, WakeOn wake, int delay)
    {
        if (!_declaring)
            throw new InvalidOperationException("Pin groups are declared in Declare only.");
        if (pins.Length is 0 or > IPinDeclarations.MaxPins)
            throw new ArgumentException($"A group has 1 to {IPinDeclarations.MaxPins} pins.", nameof(pins));
        if (wake is WakeOn.Rise or WakeOn.Fall or WakeOn.Edge && pins.Length != 1)
            throw new ArgumentException($"{wake} takes a group of one pin.", nameof(wake));
        if (delay < 0 || (delay > 0 && wake != WakeOn.Change))
            throw new ArgumentException("A delay goes with Change and is not negative.", nameof(delay));

        var indexes = new int[pins.Length];
        for (var i = 0; i < pins.Length; i++)
        {
            var index = IndexOf(pins[i]);
            if (_pins[index].Kind is not (PinKind.Input or PinKind.Output))
                throw new ArgumentException($"Pin {pins[i]} is neither an input nor an output.", nameof(pins));
            if (_pins[index].Group != None || indexes.AsSpan(0, i).Contains(index))
                throw new ArgumentException($"Pin {pins[i]} is in a group already.", nameof(pins));
            indexes[i] = index;
        }

        foreach (var index in indexes)
            _pins[index].Group = _declared.Count;
        _declared.Add(new Group { Pins = indexes, Wake = wake, Delay = delay, WriteAt = Never });
        return new PinGroup(_declared.Count - 1);
    }

    SeededRandom IPinAccess.Random => _random;

    bool IPinAccess.TimeIsUp => _timeIsUp;

    int IPinAccess.Read(int group)
    {
        var pins = _groups[group].Pins;
        var value = 0;
        for (var bit = 0; bit < pins.Length; bit++)
        {
            var level = LevelAt(pins[bit]);
            value |= (level != None ? level : Noise(_pins[pins[bit]].Number)) << bit;
        }
        return value;
    }

    bool IPinAccess.Rose(int group) => EdgeGroup(group).EdgeAt == Now && _groups[group].Rising;

    bool IPinAccess.Fell(int group) => EdgeGroup(group).EdgeAt == Now && !_groups[group].Rising;

    private Group EdgeGroup(int group) =>
        _groups[group] is { Wake: WakeOn.Rise or WakeOn.Fall or WakeOn.Edge } declared
            ? declared
            : throw new InvalidOperationException("Rose and Fell are for a group declared with an edge.");

    void IPinAccess.Write(int group, int value, int driven, int after)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(after, 1);
        var pins = _groups[group].Pins;
        for (var bit = 0; bit < pins.Length; bit++)
        {
            if (((driven >> bit) & 1) != 0 && _pins[pins[bit]].Kind != PinKind.Output)
                throw new InvalidOperationException($"Pin {_pins[pins[bit]].Number} is not an output.");
        }

        _groups[group].Value = value;
        _groups[group].Mask = driven;
        _groups[group].WriteAt = After(Now, after);
    }

    void IPinAccess.WakeIn(long nanoseconds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(nanoseconds, 1);
        _timeDue = After(Now, nanoseconds);
    }

    int IPinAccess.Control(int index)
    {
        CheckControl(index);
        return _controls[index];
    }
}
