// PROTOTYPE. Just enough of an engine to try the contract: digital nets only, one level bit per net.
using System.Numerics;
using RetroComputer.Modding;
namespace ChipContract.Engine;

public sealed class Group
{
    public required Slot Slot; public required int[] Pins; public WakeOn Wake; public int Delay; public bool Select;
    public int[] Nets = [];                 // by bit, -1 if not wired
    public int Word, Shift; public ulong Mask; public bool Straight;  // Straight: bits side by side in one word
    public long RoseAt = -1, FellAt = -1, LastChange = long.MinValue / 2; public int LastDefined = -1;
    public ulong Value, Driven; public int Generation; // what it drives, by bit of the group
}

public sealed class Slot : IPinDeclarations
{
    public required IChip Chip; public required int Id; public required Dictionary<int, int> NetOfPin; public required SeededRandom Random;
    public readonly List<Group> Declared = []; public Group[] Groups = [];
    public bool Asleep, Queued, Listed; public long Due = -1; public long Wakes;
    public PinGroup Group(ReadOnlySpan<int> pins, WakeOn wake, int delay, bool select)
    {
        Declared.Add(new Group { Slot = this, Pins = pins.ToArray(), Wake = wake, Delay = delay, Select = select });
        return new PinGroup(Declared.Count - 1);
    }
}

public sealed class Circuit(ulong seed, bool grouped = true, bool sleep = true)
{
    private const int Retention = 5000;
    private enum Kind : byte { Write, Chip, Timer, Clock }
    private struct Event { public long Time, Sequence; public Kind Kind; public Group? Group; public Slot? Slot; public int Generation; public ulong Value, Driven; }

    private readonly List<Slot> _slots = [];
    private readonly Dictionary<int, bool> _pulls = [];
    private Group[] _all = [];
    private ulong[] _level = [], _undefined = [], _floating = [], _pullOne = [], _pullZero = [], _dirty = [];
    private long[] _releasedAt = [];
    private (Group Group, ulong Mask)[][] _listeners = [], _drivers = [];
    private int[] _bitOfNet = [];
    private Event[] _heap = new Event[256]; private int _count; private long _sequence;
    private readonly Slot[] _awake = new Slot[256]; private int _awakeCount;
    private int _clockNet = -1; private int _halfPeriod;
    private Slot _clockSlot = null!; private Group _clockGroup = null!; private bool _clockHigh;
    public long Now { get; private set; }
    public long Contentions, Events, SlowReads, Weighed; public bool Weigh; public (int Net, Analog A)[] Leds = []; public double[] Volts = [];
    public Action<Circuit>? OnClockFall;

    public void Place(IChip chip, Dictionary<int, int> netOfPin) =>
        _slots.Add(new Slot { Chip = chip, Id = _slots.Count, NetOfPin = netOfPin, Random = new SeededRandom(Hash(seed, (ulong)_slots.Count, 0x1D)) });
    public void Pull(int net, bool high) => _pulls[net] = high;
    public void Clock(int net, int halfPeriod) { _clockNet = net; _halfPeriod = halfPeriod; }
    public IEnumerable<Slot> Slots => _slots;

    // ---- Compilation -------------------------------------------------------------------------------
    public void Compile(int nets)
    {
        _clockSlot = new Slot { Chip = null!, Id = -1, NetOfPin = new() { [1] = _clockNet }, Random = null! };
        _clockSlot.Group([1], WakeOn.Never, 0, false);
        foreach (var slot in _slots) slot.Chip.Declare(slot);
        var everyone = _slots.Append(_clockSlot).ToArray();
        foreach (var slot in everyone) slot.Groups = [.. slot.Declared];
        _all = [.. everyone.SelectMany(s => s.Groups)]; Volts = new double[1024];
        foreach (var g in _all) g.Nets = [.. g.Pins.Select(p => g.Slot.NetOfPin.GetValueOrDefault(p, -1))];

        // Place each net's bit: the nets of the widest groups first, side by side. Scattered on purpose when not grouped.
        _bitOfNet = new int[nets]; Array.Fill(_bitOfNet, -1);
        var next = 0;
        if (grouped)
            foreach (var g in _all.OrderByDescending(g => g.Nets.Length))
            {
                var free = g.Nets.Where(n => n >= 0 && _bitOfNet[n] < 0).Distinct().ToArray();
                if (next / 64 != (next + free.Length - 1) / 64 && free.Length > 0) next = (next / 64 + 1) * 64;
                foreach (var n in free) _bitOfNet[n] = next++;
            }
        for (var n = 0; n < nets; n++) if (_bitOfNet[n] < 0) _bitOfNet[n] = grouped ? next++ : n * 37 % 128;
        var words = _bitOfNet.Max() / 64 + 1;
        _level = new ulong[words]; _undefined = new ulong[words]; _floating = new ulong[words]; _pullOne = new ulong[words]; _pullZero = new ulong[words]; _dirty = new ulong[words];
        _releasedAt = new long[words * 64]; Array.Fill(_releasedAt, long.MinValue / 2);
        foreach (var (n, high) in _pulls) (high ? _pullOne : _pullZero)[_bitOfNet[n] / 64] |= 1UL << _bitOfNet[n] % 64;

        var listeners = new List<(Group, ulong)>[words]; var drivers = new List<(Group, ulong)>[words];
        for (var w = 0; w < words; w++) { listeners[w] = []; drivers[w] = []; }
        foreach (var g in _all)
        {
            var bits = g.Nets.Select(n => n < 0 ? -1 : _bitOfNet[n]).ToArray();
            g.Straight = bits[0] >= 0 && bits.Select((b, i) => b == bits[0] + i && b / 64 == bits[0] / 64).All(x => x);
            if (g.Straight) { g.Word = bits[0] / 64; g.Shift = bits[0] % 64; g.Mask = (bits.Length == 64 ? ~0UL : (1UL << bits.Length) - 1) << g.Shift; }
            foreach (var byWord in bits.Where(b => b >= 0).GroupBy(b => b / 64))
            {
                var mask = byWord.Aggregate(0UL, (m, b) => m | 1UL << b % 64);
                drivers[byWord.Key].Add((g, mask));
                if (g.Wake != WakeOn.Never) listeners[byWord.Key].Add((g, mask));
            }
        }
        _listeners = [.. listeners.Select(l => l.ToArray())]; _drivers = [.. drivers.Select(l => l.ToArray())];
        _clockGroup = _clockSlot.Groups[0];
        for (var w = 0; w < words; w++) { _floating[w] = ~0UL; _undefined[w] = ~0UL; _dirty[w] = ~0UL; }
    }

    public void PowerOn()
    {
        foreach (var slot in _slots) slot.Chip.PowerOn(new Pins(this, slot));
        foreach (var slot in _slots) Push(new Event { Time = 0, Kind = Kind.Timer, Slot = slot });
        Settle(all: true);
        Push(new Event { Time = _halfPeriod, Kind = Kind.Clock });
        Write(_clockGroup, 0, -1, 1);
    }

    // ---- The two steps of an instant ----------------------------------------------------------------
    public void Run(long until)
    {
        while (_count > 0 && _heap[0].Time <= until)
        {
            Now = _heap[0].Time;
            // Step 1: every change of this instant.
            while (_count > 0 && _heap[0].Time == Now)
            {
                var e = Pop(); Events++;
                switch (e.Kind)
                {
                    case Kind.Write:
                        if (e.Generation != e.Group!.Generation) break;
                        e.Group.Value = e.Value; e.Group.Driven = e.Driven;
                        if (e.Group.Straight) _dirty[e.Group.Word] = 1;
                        else foreach (var n in e.Group.Nets) if (n >= 0) _dirty[_bitOfNet[n] / 64] = 1;
                        break;
                    case Kind.Chip:
                        e.Slot!.Queued = false;
                        if (e.Slot.Due > Now) { e.Slot.Queued = true; Push(new Event { Time = e.Slot.Due, Kind = Kind.Chip, Slot = e.Slot }); }
                        else List(e.Slot);
                        break;
                    case Kind.Timer: List(e.Slot!); break;
                    case Kind.Clock:
                        _clockHigh = !_clockHigh;
                        if (!_clockHigh) OnClockFall?.Invoke(this);
                        Write(_clockGroup, _clockHigh ? 1 : 0, -1, 1);
                        Push(new Event { Time = Now + _halfPeriod, Kind = Kind.Clock });
                        break;
                }
            }
            Settle(all: false);
            // Step 2: wake the chips. What they write lands 1 ns later at the earliest, so they all see the same state.
            for (var i = 0; i < _awakeCount; i++)
            {
                var slot = _awake[i]; slot.Listed = false; slot.Wakes++;
                slot.Chip.Wake(new Pins(this, slot));
            }
            _awakeCount = 0;
        }
        Now = until;
    }

    private void List(Slot slot) { if (slot.Listed) return; slot.Listed = true; _awake[_awakeCount++] = slot; }

    private void Settle(bool all)
    {
        for (var w = 0; w < _dirty.Length; w++)
        {
            if (_dirty[w] == 0 && !all) continue;
            _dirty[w] = 0;
            // A whole word of nets resolved at once: who pulls to 1, who pulls to 0.
            ulong ones = 0, zeros = 0;
            foreach (var (g, _) in _drivers[w])
            {
                if (g.Driven == 0) continue;
                if (g.Straight) { ones |= (g.Value & g.Driven) << g.Shift; zeros |= (~g.Value & g.Driven) << g.Shift; }
                else for (var b = 0; b < g.Nets.Length; b++)
                {
                    if ((g.Driven >> b & 1) == 0 || g.Nets[b] < 0 || _bitOfNet[g.Nets[b]] / 64 != w) continue;
                    var bit = 1UL << _bitOfNet[g.Nets[b]] % 64;
                    if ((g.Value >> b & 1) != 0) ones |= bit; else zeros |= bit;
                }
            }
            var fight = ones & zeros;
            var free = ~(ones | zeros);
            ones |= free & _pullOne[w]; zeros |= free & _pullZero[w];
            var floating = ~(ones | zeros);
            if (fight != 0) Contentions += BitOperations.PopCount(fight);
            for (var released = floating & ~_floating[w]; released != 0; released &= released - 1)
                _releasedAt[w * 64 + BitOperations.TrailingZeroCount(released)] = (_undefined[w] & released & (~released + 1)) != 0 ? long.MinValue / 2 : Now;
            ulong strongOne = 0, still = fight;
            if (Weigh) for (var f = fight; f != 0; f &= f - 1)
            {
                var bitIndex = BitOperations.TrailingZeroCount(f); var m = 1UL << bitIndex; double sum = 0, up = 0; Weighed++;
                foreach (var (g, mask) in _drivers[w])
                {
                    if ((mask & m) == 0 || g.Driven == 0) continue;
                    int b = -1; if (g.Straight) b = bitIndex - g.Shift; else for (var k = 0; k < g.Nets.Length; k++) if (g.Nets[k] >= 0 && _bitOfNet[g.Nets[k]] == w * 64 + bitIndex) { b = k; break; }
                    if (b < 0 || (g.Driven >> b & 1) == 0) continue;
                    var y = 1.0 / (g.Slot.Id == 0 ? 150 : 50); sum += y; if ((g.Value >> b & 1) != 0) up += 5 * y;
                }
                var volts = up / sum; Volts[w * 64 + bitIndex] = volts;
                if (volts >= 3.5) { strongOne |= m; still &= ~m; } else if (volts <= 1.5) still &= ~m;
            }
            var undefined = still | floating;
            var level = (_level[w] & undefined) | (ones & ~fight) | strongOne;
            var changed = (level ^ _level[w]) | (undefined ^ _undefined[w]);
            _level[w] = level; _undefined[w] = undefined; _floating[w] = floating;
            foreach (var (net, a) in Leds) { var bn = _bitOfNet[net]; if (bn / 64 == w && (changed >> bn % 64 & 1) != 0) a.Drive((level >> bn % 64 & 1) != 0 ? 5 : 0); }
            if (changed == 0) continue;
            foreach (var (g, mask) in _listeners[w]) if ((changed & mask) != 0) Notify(g, w, mask);
        }
    }

    private void Notify(Group g, int w, ulong mask)
    {
        var slot = g.Slot;
        if (g.Wake == WakeOn.Change) g.LastChange = Now;
        else
        {
            if ((_undefined[w] & mask) != 0) return;
            var level = (_level[w] & mask) != 0 ? 1 : 0; var last = g.LastDefined; g.LastDefined = level;
            if (last < 0 || last == level) return;
            if (level == 1) g.RoseAt = Now; else g.FellAt = Now;
            if (g.Wake == WakeOn.Rise && level == 0 || g.Wake == WakeOn.Fall && level == 1) return;
            List(slot); return;
        }
        if (slot.Asleep && !g.Select) return;
        slot.Asleep = false;
        var due = Now;
        foreach (var each in slot.Groups) if (each.Wake == WakeOn.Change) due = Math.Max(due, each.LastChange + each.Delay);
        if (due == Now) { List(slot); return; }
        slot.Due = due;
        if (!slot.Queued) { slot.Queued = true; Push(new Event { Time = due, Kind = Kind.Chip, Slot = slot }); }
    }

    // ---- What Pins calls ------------------------------------------------------------------------------
    public int Read(Group g)
    {
        if (g.Straight && (_undefined[g.Word] & g.Mask) == 0) return (int)((_level[g.Word] & g.Mask) >> g.Shift);
        SlowReads++;
        var value = 0;
        for (var b = 0; b < g.Nets.Length; b++) if (Level(g.Nets[b], g)) value |= 1 << b;
        return value;
    }

    private bool Level(int net, Group g)
    {
        if (net < 0) return (Hash(seed, (ulong)(g.Slot.Id * 64 + 1000), (ulong)Now) & 1) != 0;
        int bit = _bitOfNet[net], w = bit / 64; var m = 1UL << bit % 64;
        if ((_undefined[w] & m) == 0) return (_level[w] & m) != 0;
        if ((_floating[w] & m) != 0 && Now - _releasedAt[bit] < Retention) return (_level[w] & m) != 0;
        return (Hash(seed, (ulong)net, (ulong)Now) & 1) != 0;
    }

    public void Write(Group g, int value, int driven, int after)
    {
        var width = (1UL << g.Pins.Length) - 1;
        ArgumentOutOfRangeException.ThrowIfLessThan(after, 1);
        Push(new Event { Time = Now + after, Kind = Kind.Write, Group = g, Generation = ++g.Generation, Value = (ulong)value & width, Driven = (ulong)driven & width });
    }

    public void Sleep(Slot slot) { if (sleep) slot.Asleep = true; }
    public void WakeIn(Slot slot, int ns) => Push(new Event { Time = Now + ns, Kind = Kind.Timer, Slot = slot });

    private static ulong Hash(ulong a, ulong b, ulong c)
    {
        var x = a ^ b * 0x9E3779B97F4A7C15 ^ c * 0xC2B2AE3D27D4EB4F;
        x = (x ^ x >> 30) * 0xBF58476D1CE4E5B9; x = (x ^ x >> 27) * 0x94D049BB133111EB; return x ^ x >> 31;
    }

    // ---- Heap --------------------------------------------------------------------------------------------
    private static bool Before(in Event a, in Event b) => a.Time < b.Time || a.Time == b.Time && a.Sequence < b.Sequence;
    private void Push(Event e)
    {
        e.Sequence = _sequence++;
        var i = _count++;
        while (i > 0) { var p = (i - 1) / 2; if (!Before(e, _heap[p])) break; _heap[i] = _heap[p]; i = p; }
        _heap[i] = e;
    }
    private Event Pop()
    {
        var top = _heap[0]; var last = _heap[--_count]; var i = 0;
        while (true) { var c = 2 * i + 1; if (c >= _count) break; if (c + 1 < _count && Before(_heap[c + 1], _heap[c])) c++; if (!Before(_heap[c], last)) break; _heap[i] = _heap[c]; i = c; }
        _heap[i] = last; return top;
    }
}
