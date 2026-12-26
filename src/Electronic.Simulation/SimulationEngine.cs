using Electronic.Contract;
using Electronic.Simulation.Compilation;
using Electronic.Simulation.Nets;
using Electronic.Simulation.Parts;
using Electronic.Simulation.Running;
using Electronic.Simulation.Timing;

namespace Electronic.Simulation;

/// <summary>
/// Simulates a circuit over simulated time: digital nets as levels in an event queue, analog ones solved in volts and amperes
/// (ADR-0028). The same seed and circuit give the same run, however time is cut into <see cref="Advance"/> calls.
/// </summary>
/// <remarks>
/// Everything the loop needs is made in <see cref="Load"/> and <see cref="Watch"/>: <see cref="Advance"/> and
/// <see cref="SetControl"/> allocate nothing.
/// </remarks>
public sealed class SimulationEngine
{
    private readonly ulong _seed;
    private readonly EngineOptions _options;
    private readonly Timeline _time;
    private readonly Reports _reports = new();
    private readonly Watches _watches = new();
    private CompiledCircuit? _circuit;
    private Stepper? _stepper;

    /// <param name="seed">What the noise and the chips' random sequences are drawn from.</param>
    public SimulationEngine(ulong seed) : this(seed, new EngineOptions()) { }

    internal SimulationEngine(ulong seed, EngineOptions options)
    {
        _seed = seed;
        _options = options;
        _time = new Timeline(options.ReverseTies);
    }

    /// <summary>Simulated time, in nanoseconds.</summary>
    public long Now => _time.Now;

    /// <summary>Whether a chip or an observer threw, which ends the run: nothing moves any more.</summary>
    public bool IsStopped => Fault is not null || ObserverFault is not null;

    public PartFault? Fault => _stepper?.Fault;

    public ObserverFault? ObserverFault => _watches.Fault;

    /// <summary>How many times the next burn-out was looked for since the last <see cref="Load"/>: for the tests.</summary>
    internal long BurnScans => _stepper?.BurnScans ?? 0;

    /// <summary>What burnt and what failed, since the last <see cref="ClearReports"/>.</summary>
    public ReadOnlySpan<SimulationReport> Reports => _reports.All;

    public void ClearReports() => _reports.Clear();

    /// <summary>
    /// Takes a circuit and runs its first instant, at <see cref="Now"/>. Called again while running, the parts left in place
    /// keep their state, and every watch is dropped: whoever wants one on the new circuit starts it after.
    /// </summary>
    /// <exception cref="InvalidOperationException">A chip or an observer threw: that run is over, and a new engine is needed.</exception>
    /// <exception cref="ArgumentException">The circuit or a part's data is wrong: nothing changes.</exception>
    public void Load(Circuit circuit)
    {
        if (IsStopped) throw new InvalidOperationException("A chip or an observer threw and the run is over: a new engine is needed.");
        CircuitCheck.Check(circuit);
        _watches.DropAll();

        var former = new Dictionary<PartState, Net?[]>();
        if (_circuit is not null)
        {
            _stepper!.NoteAll();
            foreach (var part in _circuit.Parts)
            {
                former[part] = part.PinNets;
                if (part.Chip is { } chip) chip.FormerGround = chip.GroundNets[0];
            }
        }

        var parts = Recompiler.Parts(circuit, _circuit, _time, _seed, out var added, out var moved);
        List<(ChipState Chip, Exception Exception)> failed = [];
        foreach (var part in added)
        {
            if (part.Chip is not { } chip) continue;
            try
            {
                chip.Declare();
            }
            catch (Exception exception)
            {
                failed.Add((chip, exception));
            }
        }

        _circuit = Compiler.Compile(circuit, parts, _options);
        Recompiler.CarryFloating(former, parts);
        _reports.Reserve(_circuit.Elements.Length + _circuit.Supplies.Length + _circuit.Chips.Length + 1);
        _stepper = new Stepper(_circuit, _time, _reports, _watches, _options);
        foreach (var (chip, exception) in failed)
            _stepper.Fail(chip, exception);
        foreach (var part in moved)
            if (part.Chip is { IsOn: true } chip)
                _stepper.List(chip);
        _stepper.RunFirst();
    }

    /// <summary>Runs this long, to 1 ns short of <see cref="long.MaxValue"/> at most: what would come later never does.</summary>
    public void Advance(long nanoseconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nanoseconds);
        var stepper = Running();
        var target = Math.Min(Timeline.After(_time.Now, nanoseconds), Timeline.Never - 1);
        while (stepper.Fault is null && _watches.Fault is null)
        {
            var next = Math.Min(_time.Events.NextTime, stepper.NextBurn);
            if (next > target)
            {
                _time.Now = target;
                return;
            }
            _time.Now = next;
            stepper.Run();
        }
    }

    /// <summary>Moves a control of a part, at <see cref="Now"/>. Never compiles again.</summary>
    /// <exception cref="ArgumentException">There is no such part, or it has no such control.</exception>
    public void SetControl(int partId, int control, int value)
    {
        var stepper = Running();
        var part = Part(partId);
        if ((uint)control >= (uint)part.Controls.Length) throw new ArgumentException($"Part {partId} has no control {control}.", nameof(control));
        if (IsStopped || part.Controls[control] == value) return;

        var contacts = part.Contacts;
        for (var i = 0; i < contacts.Length; i++)
        {
            var data = part.Data.Contacts[i];
            if (data.Control == control
                && (value == data.ClosedAt || part.Controls[control] == data.ClosedAt))
                stepper.NeedsRefresh = true;
        }
        part.Controls[control] = value;
        if (part.Chip is { IsOn: true } chip) stepper.List(chip);
        stepper.Run();
    }

    /// <summary>
    /// Watches parts of the circuit, given to the observer by their rank in <paramref name="partIds"/>, and calls its
    /// <see cref="IRunObserver.Begin"/> at once. From then on it is observed at the end of each instant that changed something
    /// of them. On a stopped engine the watch comes back dropped and nothing is called.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such part: nothing is watched.</exception>
    /// <exception cref="InvalidOperationException">No circuit is loaded, or an observer is being called.</exception>
    public RunWatch Watch(IRunObserver observer, IReadOnlyList<int> partIds)
    {
        ArgumentNullException.ThrowIfNull(observer);
        Running();
        if (_watches.IsCalling) throw new InvalidOperationException("A watch cannot start while an observer is called.");
        var parts = new PartState[partIds.Count];
        for (var i = 0; i < parts.Length; i++)
            parts[i] = Part(partIds[i]);

        var watch = new RunWatch(observer, parts, _time, _circuit!.Bits, _seed);
        if (IsStopped) watch.Drop();
        else _watches.Start(watch, _time.Now);
        return watch;
    }

    /// <summary>Drops every watch, as when the power goes off.</summary>
    public void DropWatches() => _watches.DropAll();

    /// <summary>A net as the host sees it.</summary>
    public NetReading Read(int net)
    {
        Running();
        if ((uint)net >= (uint)_circuit!.HostNets) throw new ArgumentOutOfRangeException(nameof(net), net, "The circuit has no such net.");
        var state = _circuit.Nets[net];
        var volts = state.Host.Volts;
        var isHeld = state.Host.IsHeld;
        // The word-parallel path keeps no voltage: it is worked out when asked for.
        if (state.Path == NetPath.Word && (_circuit.Bits.Apart[state.Word] & state.Mask) == 0)
        {
            isHeld = DigitalNets.Resolve(state, out volts);
            volts = isHeld ? View.Snap(volts) : state.Host.Volts;
        }

        var level = !isHeld && _time.Now - View.Retention >= state.Host.ReleasedAt ? Level.Undefined
            : volts >= state.HighVolts ? Level.High
            : volts <= state.LowVolts ? Level.Low
            : Level.Undefined;
        return new NetReading(volts, level, !isHeld);
    }

    /// <summary>Whether a net is worked out by the solver, by what is wired to it.</summary>
    public bool IsSolved(int net)
    {
        Running();
        if ((uint)net >= (uint)_circuit!.HostNets) throw new ArgumentOutOfRangeException(nameof(net), net, "The circuit has no such net.");
        return _circuit.Nets[net].IsSolved;
    }

    /// <summary>The current through a one-way element, in amperes.</summary>
    public double Current(int partId, int element) => Element(partId, element).Current;

    /// <summary>The current through a resistor, in amperes, from its first pin to its second.</summary>
    public double ResistorCurrent(int partId, int resistor)
    {
        var state = Part(partId).Resistors[resistor];
        if (state.Role == ResistorRole.Solved) return state.Current;
        if (state.Role == ResistorRole.Open) return 0;

        var rail = state.First!.IsRail ? state.First : state.Second!;
        var net = state.Other(rail);
        if (!rail.IsHeld || !DigitalNets.Resolve(net, out var volts)) return 0;
        var current = (volts - rail.Potential) * state.Conductance;
        return ReferenceEquals(net, state.First) ? current : -current;
    }

    public double Brightness(int partId, int element) => Element(partId, element).Brightness;

    /// <summary>Brightness times nanoseconds since the part was loaded: the difference of two over the time between is an average.</summary>
    public double BrightnessSum(int partId, int element) => Element(partId, element).BrightnessSumAt(_time.Now);

    /// <summary>The overload of an element, from 0 to 1.</summary>
    public double Overload(int partId, int element) => Element(partId, element).Overload?.At(_time.Now) ?? 0;

    public bool IsElementBurnt(int partId, int element) => Element(partId, element).IsBurnt;

    /// <summary>Whether the chip of the part has power and runs.</summary>
    public bool IsPowered(int partId) => Part(partId).Chip is { IsOn: true };

    public bool IsChipBurnt(int partId) => Part(partId).Chip is { IsBurnt: true };

    public bool IsSupplyBurnt(int partId, int supply) => Part(partId).Supplies[supply].IsBurnt;

    public double SupplyOverload(int partId, int supply) => Part(partId).Supplies[supply].Overload.At(_time.Now);

    /// <summary>
    /// A digest of the state: time, every net by its number, what the chips drive and the overloads. It does not depend on how
    /// the nets are laid out in memory.
    /// </summary>
    public ulong StateFingerprint()
    {
        Running();
        var digest = Noise.Hash(0, (ulong)_time.Now);
        for (var n = 0; n < _circuit!.HostNets; n++)
        {
            var reading = Read(n);
            digest = Noise.Hash(digest, (ulong)BitConverter.DoubleToInt64Bits(reading.Volts), (ulong)reading.Level, reading.IsFloating ? 1UL : 0);
        }
        foreach (var part in _circuit.Parts)
        {
            if (part.Chip is { } chip)
            {
                foreach (var group in chip.Groups)
                    digest = Noise.Hash(digest, (ulong)group.Value, (ulong)group.Driven);
                digest = Fold(digest, chip.Overload.At(_time.Now));
            }
            foreach (var element in part.Elements)
                digest = Fold(digest, element.Overload?.At(_time.Now) ?? 0);
            foreach (var supply in part.Supplies)
                digest = Fold(digest, supply.Overload.At(_time.Now));
        }
        return digest;

        static ulong Fold(ulong digest, double value) => Noise.Hash(digest, (ulong)BitConverter.DoubleToInt64Bits(value));
    }

    private Stepper Running() => _stepper ?? throw new InvalidOperationException("No circuit is loaded.");

    private PartState Part(int id)
    {
        Running();
        return _circuit!.PartsById.TryGetValue(id, out var part) ? part : throw new ArgumentException($"There is no part {id}.", nameof(id));
    }

    private ElementState Element(int partId, int element) => Part(partId).Elements[element];
}
