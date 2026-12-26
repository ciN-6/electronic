using Electronic.Contract;
using Electronic.Simulation.Nets;
using Electronic.Simulation.Parts;
using Electronic.Simulation.Timing;

namespace Electronic.Simulation;

/// <summary>The observer that threw, which stopped the engine: told apart from a <see cref="PartFault"/>.</summary>
public sealed record ObserverFault(RunWatch Watch, Exception Exception, long Time);

/// <summary>
/// One observer's watch on parts of a run: it serves the <see cref="ObservedParts"/>, and keeps what the observer was last
/// shown, to call it only when that changes.
/// </summary>
public sealed class RunWatch : IRunWatch, IObservedAccess
{
    /// <summary>One watched pin: the net it is on, if any, and how its part counts from it.</summary>
    /// <param name="View">Its chip's view of the net, else the host's.</param>
    /// <param name="Ground">What to count the host's view from, for a pin of a chip that has no view of its own.</param>
    private readonly record struct Pin(int Part, int Number, Net? Net, View? View, Net? Ground, double LowVolts, double HighVolts);

    private readonly Timeline _time;
    private readonly NetBits _bits;
    private readonly ulong _seed;

    // Every pin of every part, those of one part side by side from its start; the same for the elements.
    private readonly Pin[] _pins;
    private readonly ElementState[] _elements;
    private readonly int[] _pinStart, _elementStart;

    private readonly double[] _volts, _amperes;
    private readonly int[] _levels;
    private bool _raised;

    internal RunWatch(IRunObserver observer, PartState[] parts, Timeline time, NetBits bits, ulong seed)
    {
        Observer = observer;
        _time = time;
        _bits = bits;
        _seed = seed;
        _pinStart = new int[parts.Length + 1];
        _elementStart = new int[parts.Length + 1];
        for (var p = 0; p < parts.Length; p++)
        {
            _pinStart[p + 1] = _pinStart[p] + parts[p].Data.Pins.Count;
            _elementStart[p + 1] = _elementStart[p] + parts[p].Elements.Length;
        }
        _pins = [.. parts.SelectMany(PinsOf)];
        _elements = [.. parts.SelectMany(part => part.Elements)];
        _volts = new double[_pins.Length];
        _levels = new int[_pins.Length];
        _amperes = new double[_elements.Length];
        Sample();
    }

    public IRunObserver Observer { get; }

    /// <summary>Whether it was dropped, by <see cref="Drop"/> or by the engine.</summary>
    public bool IsDropped { get; private set; }

    public void Drop()
    {
        IsDropped = true;
        _raised = false;
    }

    /// <summary>
    /// Whether the observer asked to be heard since the last call of this, which forgets it: the host then calls
    /// <see cref="IRunObserver.Raised"/>.
    /// </summary>
    public bool TakeRaised()
    {
        var raised = _raised;
        _raised = false;
        return raised;
    }

    private static IEnumerable<Pin> PinsOf(PartState part) => part.Data.Pins.Select((data, rank) =>
    {
        var net = part.PinNets[rank];
        var thresholds = part.Data.Thresholds;
        var ground = part.Chip?.GroundNets[0];
        var view = net?.Readers.FirstOrDefault(view => view.Ground == ground);
        return new Pin(part.Id, data.Number, net, view ?? net?.Host, view is null ? ground : null, thresholds.LowVolts, thresholds.HighVolts);
    });

    /// <summary>Notes what the watched parts show, and says whether that changed since the last time.</summary>
    internal bool Sample()
    {
        var changed = false;
        for (var i = 0; i < _pins.Length; i++)
        {
            var volts = VoltsOf(_pins[i]);
            var level = LevelOf(_pins[i], volts);
            changed |= volts != _volts[i] || level != _levels[i];
            _volts[i] = volts;
            _levels[i] = level;
        }
        for (var i = 0; i < _elements.Length; i++)
        {
            var current = _elements[i].Current;
            changed |= current != _amperes[i];
            _amperes[i] = current;
        }
        return changed;
    }

    private double VoltsOf(in Pin pin)
    {
        if (pin.Net is not { } net) return 0;
        var view = pin.View!;
        var offset = pin.Ground is { IsHeld: true } ground ? ground.Potential : 0;
        // The word-parallel path keeps no voltage: it is worked out when asked for, and nothing is written.
        if (net.Path == NetPath.Word && (_bits.Apart[net.Word] & net.Mask) == 0 && DigitalNets.Resolve(net, out var volts))
            return View.Snap(volts - (view.Ground is { IsHeld: true } own ? own.Potential : offset));
        return offset == 0 ? view.Volts : View.Snap(view.Volts - offset);
    }

    private int LevelOf(in Pin pin, double volts)
    {
        if (pin.Net is not { } net) return View.Undefined;
        if ((_bits.Apart[net.Word] & net.Mask) == 0)
            return (_bits.Level[net.Word] & net.Mask) != 0 ? View.High : View.Low;
        var view = pin.View!;
        if (!view.IsHeld && _time.Now - View.Retention >= view.ReleasedAt) return View.Undefined;
        return volts >= pin.HighVolts ? View.High : volts <= pin.LowVolts ? View.Low : View.Undefined;
    }

    private ref readonly Pin Find(int part, int number)
    {
        CheckPart(part);
        for (var i = _pinStart[part]; i < _pinStart[part + 1]; i++)
            if (_pins[i].Number == number)
                return ref _pins[i];
        throw new ArgumentException($"Watched part {part} has no pin {number}.", nameof(number));
    }

    private ElementState Element(int part, int element)
    {
        CheckPart(part);
        if ((uint)element >= (uint)(_elementStart[part + 1] - _elementStart[part]))
            throw new ArgumentException($"Watched part {part} has no element {element}.", nameof(element));
        return _elements[_elementStart[part] + element];
    }

    private void CheckPart(int part)
    {
        if ((uint)part >= (uint)(_pinStart.Length - 1)) throw new ArgumentException($"No part {part} is watched.", nameof(part));
    }

    long IObservedAccess.Now => _time.Now;

    int IObservedAccess.Count => _pinStart.Length - 1;

    bool IObservedAccess.IsHigh(int part, int pin)
    {
        ref readonly var found = ref Find(part, pin);
        var level = LevelOf(found, VoltsOf(found));
        if (level != View.Undefined) return level == View.High;
        return (found.Net is { } net
            ? Noise.Level(_seed, net, _time.Now)
            : Noise.Level(_seed, found.Part, found.Number, _time.Now)) != 0;
    }

    double IObservedAccess.Volts(int part, int pin) => VoltsOf(Find(part, pin));

    double IObservedAccess.Amperes(int part, int element) => Element(part, element).Current;

    double IObservedAccess.Brightness(int part, int element) => Element(part, element).Brightness;

    bool IObservedAccess.IsLit(int part, int element)
    {
        var state = Element(part, element);
        return state.Data.Light is { } light && state.Current >= light.LitAmperes;
    }

    void IObservedAccess.Raise() => _raised = !IsDropped;
}
