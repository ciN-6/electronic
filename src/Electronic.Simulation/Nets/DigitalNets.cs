using System.Numerics;
using Electronic.Contract.Electrical;
using Electronic.Simulation.Compilation;
using Electronic.Simulation.Parts;
using Electronic.Simulation.Timing;

namespace Electronic.Simulation.Nets;

/// <summary>
/// The nets kept out of the solver: the nets of a word are settled together by OR and masks, and those with no single level
/// (contention, floating, a driver too weak for the pulls) one by one, by the average of their drivers weighted by
/// conductance (ADR-0018). Also the bits of every net.
/// </summary>
internal sealed class DigitalNets
{
    private readonly CompiledCircuit _circuit;
    private readonly PinWatch _watch;
    private readonly Timeline _time;

    // By word: the nets settled together, those settled alone, what their resistors pull them to with no output, and those
    // that nothing holds.
    private readonly ulong[] _together, _alone, _pullOne, _pullZero, _floating;
    private readonly bool[] _isDirty;
    private readonly int[] _dirty;
    private int _dirtyCount;

    public DigitalNets(CompiledCircuit circuit, PinWatch watch, Timeline time)
    {
        _circuit = circuit;
        _watch = watch;
        _time = time;
        var words = circuit.WordDrivers.Length;
        _together = new ulong[words];
        _alone = new ulong[words];
        _pullOne = new ulong[words];
        _pullZero = new ulong[words];
        _floating = new ulong[words];
        _isDirty = new bool[words];
        _dirty = new int[words];
    }

    /// <summary>After a refresh of the rails and of the chips' power: how each net is worked out from now on.</summary>
    public void Classify()
    {
        Array.Clear(_together);
        Array.Clear(_alone);
        Array.Clear(_pullOne);
        Array.Clear(_pullZero);
        var nets = _circuit.Nets;
        for (var n = 0; n < nets.Length; n++)
        {
            var net = nets[n];
            net.Path = net.IsHeld ? (net.Island == 0 ? NetPath.Fixed : NetPath.Solver)
                : net.IsSolved || (net.IsRail && (net.HasContact || net.HasSeveralGrounds)) || ReachesAnotherIsland(net) ? NetPath.Solver
                : NetPath.Own;
        }

        var resistors = _circuit.Resistors;
        for (var i = 0; i < resistors.Length; i++)
            resistors[i].Role = RoleOf(resistors[i]);

        for (var n = 0; n < nets.Length; n++)
            if (nets[n].Path == NetPath.Own)
                ClassifyDigital(nets[n]);
    }

    /// <summary>
    /// Whether what a net is on, or counts from, lies on another island than the main one: that island may be joined to the
    /// main one through a resistor, which only the solver can tell.
    /// </summary>
    private static bool ReachesAnotherIsland(Net net)
    {
        if (net.Ground is { IsHeld: true, Island: > 0 }) return true;
        var resistors = net.Resistors;
        for (var i = 0; i < resistors.Length; i++)
            if (resistors[i].Other(net) is { IsHeld: true, Island: > 0 })
                return true;
        var drivers = net.Drivers;
        for (var i = 0; i < drivers.Length; i++)
            if (drivers[i].Group.Chip is { IsOn: true, Island: > 0 })
                return true;
        return false;
    }

    private static ResistorRole RoleOf(ResistorState resistor)
    {
        var (first, second) = (resistor.First, resistor.Second);
        if (first is null || second is null || IsDeadRail(first) || IsDeadRail(second)) return ResistorRole.Open;
        var pulls = (first.IsRail && second.Path == NetPath.Own) || (second.IsRail && first.Path == NetPath.Own);
        return pulls ? ResistorRole.Pull : ResistorRole.Solved;
    }

    /// <summary>A net on a terminal of a supply that holds nothing any more.</summary>
    public static bool IsDeadRail(Net net) => net.IsRail && !net.IsHeld;

    /// <summary>
    /// A net is settled with its word only if that cannot differ from working it out alone: each output by itself, against all
    /// the pulls, and its rail by itself, must give a clean level to every reader.
    /// </summary>
    private void ClassifyDigital(Net net)
    {
        var ground = net.Ground;
        var offset = ground is { IsHeld: true } ? ground.Potential : 0;
        double low = Thresholds.Cmos.LowVolts, high = Thresholds.Cmos.HighVolts;
        var read = false;
        var pins = net.Pins;
        for (var i = 0; i < pins.Length; i++)
        {
            var chip = pins[i].Group.Chip;
            if (!chip.IsOn) continue;
            var thresholds = chip.Part.Data.Thresholds;
            low = read ? Math.Min(low, thresholds.LowVolts) : thresholds.LowVolts;
            high = read ? Math.Max(high, thresholds.HighVolts) : thresholds.HighVolts;
            read = true;
        }

        var (sum, conductance) = Pulls(net, 0, 0);
        var together = true;
        var drivers = net.Drivers;
        for (var i = 0; i < drivers.Length; i++)
        {
            var chip = drivers[i].Group.Chip;
            if (!chip.IsOn) continue;
            var g = drivers[i].OutputConductance;
            together &= View.Snap((g * chip.HighRail + sum) / (g + conductance) - offset) >= high
                && View.Snap(chip.HighRail - offset) >= high
                && View.Snap((g * chip.LowRail + sum) / (g + conductance) - offset) <= low
                && View.Snap(chip.LowRail - offset) <= low;
        }

        if (conductance > 0)
        {
            var pulled = View.Snap(sum / conductance - offset);
            if (pulled >= high) _pullOne[net.Word] |= net.Mask;
            else if (pulled <= low) _pullZero[net.Word] |= net.Mask;
            else together = false;
        }

        if (together)
        {
            net.Path = NetPath.Word;
            _together[net.Word] |= net.Mask;
        }
        else
            _alone[net.Word] |= net.Mask;
    }

    private static (double Sum, double Conductance) Pulls(Net net, double sum, double conductance)
    {
        var resistors = net.Resistors;
        for (var i = 0; i < resistors.Length; i++)
        {
            var resistor = resistors[i];
            if (resistor.Role != ResistorRole.Pull) continue;
            var rail = resistor.Other(net);
            if (!rail.IsHeld) continue;
            sum += resistor.Conductance * rail.Potential;
            conductance += resistor.Conductance;
        }
        return (sum, conductance);
    }

    /// <summary>The voltage of a digital net, if anything holds it.</summary>
    public static bool Resolve(Net net, out double volts)
    {
        volts = 0;
        double sum = 0, conductance = 0;
        var drivers = net.Drivers;
        for (var i = 0; i < drivers.Length; i++)
        {
            var pin = drivers[i];
            var group = pin.Group;
            var chip = group.Chip;
            if (!chip.IsOn || (group.Driven >> pin.Index & 1) == 0) continue;
            sum += pin.OutputConductance * ((group.Value >> pin.Index & 1) != 0 ? chip.HighRail : chip.LowRail);
            conductance += pin.OutputConductance;
        }
        (sum, conductance) = Pulls(net, sum, conductance);
        if (conductance == 0) return false;
        volts = sum / conductance;
        return true;
    }

    /// <summary>Works out each view of a digital net from what drives it now.</summary>
    public void ResolveViews(Net net)
    {
        var isHeld = Resolve(net, out var volts);
        Set(net.Host, isHeld, volts);
        var readers = net.Readers;
        for (var i = 0; i < readers.Length; i++)
        {
            var ground = readers[i].Ground!;
            Set(readers[i], isHeld, volts - (ground.IsHeld ? ground.Potential : 0));
        }
    }

    private void Set(View view, bool isHeld, double volts)
    {
        if (isHeld) view.Hold(volts);
        else view.Release(_time.Now);
    }

    /// <summary>
    /// Sets the bit of a net from its views: clean when every powered reader reads the same defined level. Also notes whether
    /// nothing holds it.
    /// </summary>
    public void UpdateBits(Net net)
    {
        var host = net.Host;
        var isFloating = !host.IsHeld;
        var level = View.Undefined;
        var agree = host.IsHeld;
        var read = false;
        var pins = net.Pins;
        for (var i = 0; i < pins.Length; i++)
        {
            var chip = pins[i].Group.Chip;
            var view = pins[i].View;
            isFloating &= !view.IsHeld;
            if (!chip.IsOn) continue;
            var thresholds = chip.Part.Data.Thresholds;
            var seen = view.IsHeld ? view.LevelAt(_time.Now, thresholds.LowVolts, thresholds.HighVolts) : View.Undefined;
            agree &= seen != View.Undefined && (!read || seen == level);
            level = seen;
            read = true;
        }
        if (!read && agree)
        {
            level = host.LevelAt(_time.Now, Thresholds.Cmos.LowVolts, Thresholds.Cmos.HighVolts);
            agree = level != View.Undefined;
        }

        var bits = _circuit.Bits;
        var (word, mask) = (net.Word, net.Mask);
        bits.Apart[word] = agree ? bits.Apart[word] & ~mask : bits.Apart[word] | mask;
        bits.Level[word] = agree && level == View.High ? bits.Level[word] | mask : bits.Level[word] & ~mask;
        _floating[word] = isFloating ? _floating[word] | mask : _floating[word] & ~mask;
    }

    /// <summary>
    /// Before a net stops being driven or the rails change: the word-parallel path keeps no voltage, so the one the net has now
    /// is worked out, to be what it keeps.
    /// </summary>
    public void Materialize(Net net)
    {
        if (net.Path is NetPath.Word or NetPath.Own)
            ResolveViews(net);
    }

    public void MarkDirty(int word)
    {
        if (_isDirty[word]) return;
        _isDirty[word] = true;
        _dirty[_dirtyCount++] = word;
    }

    public void ClearDirty()
    {
        for (var i = 0; i < _dirtyCount; i++)
            _isDirty[_dirty[i]] = false;
        _dirtyCount = 0;
    }

    public void Settle()
    {
        for (var i = 0; i < _dirtyCount; i++)
            Settle(_dirty[i]);
        ClearDirty();
    }

    private void Settle(int word)
    {
        ulong ones = 0, zeros = 0;
        var entries = _circuit.WordDrivers[word];
        for (var i = 0; i < entries.Length; i++)
        {
            ones |= entries[i].Ones;
            zeros |= entries[i].Zeros;
        }

        var bits = _circuit.Bits;
        var driven = ones | zeros;
        var pulled = _pullOne[word] | _pullZero[word];
        var clean = (driven & ~(ones & zeros)) | (~driven & pulled);
        var fast = _together[word] & clean & ~bits.Apart[word];
        var level = ones | (~driven & _pullOne[word]);

        // Clean before and after: what changed is one XOR.
        var changed = (bits.Level[word] ^ level) & fast;
        bits.Level[word] ^= changed;
        while (changed != 0)
        {
            var bit = BitOperations.TrailingZeroCount(changed);
            changed &= changed - 1;
            var pins = _circuit.NetOfBit[word * 64 + bit]!.Pins;
            var now = (int)(bits.Level[word] >> bit & 1);
            for (var i = 0; i < pins.Length; i++)
            {
                pins[i].Had = now ^ 1;
                _watch.Compare(pins[i], now);
            }
        }

        var rest = (_together[word] | _alone[word]) & ~fast & ~(_floating[word] & ~driven & ~pulled);
        while (rest != 0)
        {
            var bit = BitOperations.TrailingZeroCount(rest);
            rest &= rest - 1;
            var net = _circuit.NetOfBit[word * 64 + bit]!;
            _watch.Note(net);
            ResolveViews(net);
            UpdateBits(net);
            _watch.Compare(net);
        }
    }
}
