using Electronic.Contract;
using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;
using Electronic.Host.Builds;
using Electronic.Simulation;

namespace Electronic.Host.Logic;

/// <summary>A part whose code failed, or cannot run, which cuts the power.</summary>
internal sealed record PartFailure(string PartId, Exception Error);

/// <summary>
/// A workbench from the moment it is switched on until it is switched off: the engine, the chips, the pace of simulated
/// time and what the snapshots showed. Used on the logic thread alone.
/// </summary>
/// <remarks>Brought over from LogicLoop.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class PoweredRun
{
    /// <summary>The most simulated time one slice runs: 4 ms.</summary>
    public const long SliceNanoseconds = 4_000_000;

    /// <summary>Simulated time for one of real time.</summary>
    public const double SimulationSpeed = 1;

    /// <summary>Behind by more than this much real time, the simulation drops what it owes.</summary>
    private static readonly TimeSpan LateThreshold = TimeSpan.FromMilliseconds(250);

    private static readonly TimeSpan ShortestWait = TimeSpan.FromMilliseconds(1);

    private readonly IReadOnlyDictionary<string, PartData> _parts;
    private readonly SimulationEngine _engine;
    private readonly TimeProvider _time;
    private readonly Dictionary<int, IChip?> _chips = [];

    // Of each part with one-way elements in the circuit: where the average of the next snapshot starts, and where it
    // ended in the last one published.
    private readonly Dictionary<int, Mark> _since = [];
    private readonly Dictionary<int, Mark> _shown = [];
    private IReadOnlyList<PlacedPart> _lit = [];
    private BuildState _build = new(0, [], []);
    private long _paceStart;
    private long _paceStartSimulated;

    public PoweredRun(IReadOnlyDictionary<string, PartData> parts, ulong seed, TimeProvider time)
    {
        _parts = parts;
        _engine = new(seed);
        _time = time;
        _paceStart = time.GetTimestamp();
    }

    /// <summary>The part that failed; the run is then over.</summary>
    public PartFailure? Failure { get; private set; }

    /// <summary>The observer that threw in the engine; the run is then over.</summary>
    public ObserverFault? ObserverFault => _engine.ObserverFault;

    /// <summary>Starts a watch on parts of the loaded circuit.</summary>
    public RunWatch Watch(IRunObserver observer, IReadOnlyList<int> partIds) => _engine.Watch(observer, partIds);

    /// <summary>Compiles the build. The parts that stay keep their chip and their state; a new one gets its chip.</summary>
    public void Load(BuildState build)
    {
        _build = build;
        var gone = _chips.Keys.Except(build.Parts.Select(part => part.Id)).ToList();
        foreach (var id in gone)
        {
            _chips.Remove(id);
            _since.Remove(id);
            _shown.Remove(id);
        }

        var instances = new HashSet<IChip>(_chips.Values.OfType<IChip>(), ReferenceEqualityComparer.Instance);
        var added = new List<PlacedPart>();
        foreach (var part in build.Parts)
        {
            if (_chips.ContainsKey(part.Id))
                continue;

            var data = _parts[part.PartId];
            try
            {
                var chip = data.Part?.CreateChip();
                if (chip is not null)
                    Check(data.Electrical, isNew: instances.Add(chip));
                _chips.Add(part.Id, chip);
            }
            catch (Exception error)
            {
                Failure = new(part.PartId, error);
                return;
            }

            added.Add(part);
        }

        _engine.Load(BuildCircuit.From(build, _parts, id => _chips[id]));
        NoteFault();

        _lit = [.. build.Parts.Where(part => _parts[part.PartId] is { Pins.Count: > 0, Electrical.OneWayElements.Count: > 0 })];
        foreach (var part in added.Where(_lit.Contains))
            _since[part.Id] = new(_engine.Now, new double[_parts[part.PartId].Electrical.OneWayElements.Count]);

        // So that the engine is never given what it would refuse as the program's fault.
        static void Check(ElectricalData data, bool isNew)
        {
            if (data.Power is null || data.Pins.All(pin => pin.Kind != PinKind.Power) || data.Pins.All(pin => pin.Kind != PinKind.Ground))
                throw new InvalidOperationException("The part has a chip, and its data gives it no supply voltage, power pin or ground pin.");
            if (!isNew)
                throw new InvalidOperationException("The part gave the chip of another part.");
        }
    }

    /// <summary>Simulates what is owed since the last slice, at most <see cref="SliceNanoseconds"/>.</summary>
    /// <returns><see cref="TimeSpan.Zero"/> while time is still owed, else how long until a slice is.</returns>
    public TimeSpan Advance()
    {
        var now = _time.GetTimestamp();
        var owed = (long)(_time.GetElapsedTime(_paceStart, now).Ticks * TimeSpan.NanosecondsPerTick * SimulationSpeed)
            - (_engine.Now - _paceStartSimulated);
        if (owed > LateThreshold.Ticks * TimeSpan.NanosecondsPerTick * SimulationSpeed)
        {
            (_paceStart, _paceStartSimulated) = (now, _engine.Now);
            owed = SliceNanoseconds;
        }

        var slice = Math.Clamp(owed, 0, SliceNanoseconds);
        if (slice > 0)
        {
            _engine.Advance(slice);
            NoteFault();
        }

        var still = owed - slice;
        if (still >= SliceNanoseconds)
            return TimeSpan.Zero;

        var wait = TimeSpan.FromTicks((long)((SliceNanoseconds - still) / (TimeSpan.NanosecondsPerTick * SimulationSpeed)));
        return wait < ShortestWait ? ShortestWait : wait;
    }

    public void SetControl(int id, int control, int value)
    {
        // A part with no pin is not in the circuit.
        if (_parts[_build.Parts.First(part => part.Id == id).PartId].Pins.Count == 0)
            return;

        _engine.SetControl(id, control, value);
        NoteFault();
    }

    /// <summary>What burnt since the last call.</summary>
    public IReadOnlyList<SimulationReport> TakeReports()
    {
        // No list is made while nothing happens: this is the simulation loop.
        if (_engine.Reports.IsEmpty)
            return [];

        List<SimulationReport> reports = [.. _engine.Reports.ToArray().Where(report => report.Kind != SimulationReportKind.PartFault)];
        _engine.ClearReports();
        return reports;
    }

    /// <summary>What the build shows now.</summary>
    /// <param name="lastTaken">Whether what the last call gave was taken: else its time counts in this average too.</param>
    public RunState Read(bool lastTaken)
    {
        if (lastTaken)
        {
            foreach (var (id, mark) in _shown)
                _since[id] = mark;
        }

        var now = _engine.Now;
        var elements = new Dictionary<int, IReadOnlyList<ElementLight>>(_lit.Count);
        foreach (var part in _lit)
        {
            var since = _since[part.Id];
            var sums = new double[since.Sums.Length];
            var lights = new ElementLight[sums.Length];
            for (var i = 0; i < sums.Length; i++)
            {
                sums[i] = _engine.BrightnessSum(part.Id, i);
                var brightness = now > since.Time ? (sums[i] - since.Sums[i]) / (now - since.Time) : _engine.Brightness(part.Id, i);
                lights[i] = new(Math.Clamp(brightness, 0, 1), _engine.Overload(part.Id, i));
            }

            _shown[part.Id] = new(now, sums);
            elements.Add(part.Id, lights);
        }

        return new(now, elements);
    }

    private void NoteFault()
    {
        if (_engine.Fault is not null)
            Failure = Blame(_engine.Fault);
    }

    // Apart from NoteFault, which would otherwise make the lambda's closure at every slice, fault or not.
    private PartFailure Blame(PartFault fault) => new(_build.Parts.First(part => part.Id == fault.PartId).PartId, fault.Exception);

    private readonly record struct Mark(long Time, double[] Sums);
}
