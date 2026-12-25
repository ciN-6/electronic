using Electronic.Contract.Chips;
using Electronic.Simulation.Analog;
using Electronic.Simulation.Compilation;
using Electronic.Simulation.Nets;
using Electronic.Simulation.Parts;
using Electronic.Simulation.Power;
using Electronic.Simulation.Timing;

namespace Electronic.Simulation.Running;

/// <summary>
/// Runs one instant of a compiled circuit, in two steps (ADR-0019): every change of the instant is applied and the nets worked
/// out, then the chips concerned are woken. Allocates nothing once made.
/// </summary>
internal sealed class Stepper
{
    private readonly CompiledCircuit _circuit;
    private readonly Timeline _time;
    private readonly Rails _rails;
    private readonly PinWatch _watch;
    private readonly DigitalNets _digital;
    private readonly SolverGroups _groups;
    private readonly Solver _solver;
    private readonly Reports _reports;
    private readonly bool _reverseTies;

    // The events of the instant being run.
    private readonly GroupState[] _writes;
    private readonly ChipState[] _delayed, _requests;
    private int _writeCount, _delayedCount, _requestCount;

    public Stepper(CompiledCircuit circuit, Timeline time, Reports reports, EngineOptions options)
    {
        _circuit = circuit;
        _time = time;
        _reports = reports;
        _reverseTies = options.ReverseTies;
        _rails = new Rails(circuit);
        _watch = new PinWatch(time, circuit.Bits, circuit.Chips.Length);
        _digital = new DigitalNets(circuit, _rails, _watch, time);
        _groups = new SolverGroups(circuit);
        _solver = new Solver(circuit, _groups, _rails);
        _writes = new GroupState[circuit.Groups.Length];
        _delayed = new ChipState[circuit.Chips.Length];
        _requests = new ChipState[circuit.Chips.Length];
        time.Events.EnsureCapacity(8 * (circuit.Groups.Length + circuit.Chips.Length));
    }

    /// <summary>The rails must be worked out again at the next instant run.</summary>
    public bool NeedsRefresh { get; set; }

    /// <summary>The next instant something burns out, <see cref="long.MaxValue"/> with nothing on its way to.</summary>
    public long NextBurn { get; private set; } = long.MaxValue;

    /// <summary>The chip that threw, if any: the run ends there.</summary>
    public PartFault? Fault { get; set; }

    public DigitalNets Digital => _digital;

    public void List(ChipState chip) => _watch.List(chip);

    public void Run()
    {
        _time.Pass++;
        Burn();
        TakeEvents();
        ApplyWrites();
        if (NeedsRefresh) Refresh(note: true);
        else Settle();
        Schedule();
        if (Fault is null) Wake();
        FindNextBurn();
    }

    private void Burn()
    {
        var now = _time.Now;
        if (now < NextBurn) return;
        var parts = _circuit.Parts;
        for (var p = 0; p < parts.Length; p++)
        {
            var part = parts[p];
            var elements = part.Elements;
            for (var i = 0; i < elements.Length; i++)
            {
                var element = elements[i];
                if (element.IsBurnt || element.Overload is null || element.Overload.BurnsAt > now) continue;
                element.Burn(now);
                _groups.MarkDirty(element.Group);
                _reports.Add(new SimulationReport(SimulationReportKind.ElementBurnOut, part.Id, i, now));
            }
            if (part.Chip is { IsBurnt: false } chip && chip.Overload.BurnsAt <= now)
            {
                chip.IsBurnt = true;
                chip.Overload.Fill();
                NeedsRefresh = true;
                _reports.Add(new SimulationReport(SimulationReportKind.ChipBurnOut, part.Id, 0, now));
            }
            var supplies = part.Supplies;
            for (var i = 0; i < supplies.Length; i++)
            {
                var supply = supplies[i];
                if (supply.IsBurnt || supply.Overload.BurnsAt > now) continue;
                supply.IsBurnt = true;
                supply.Overload.Fill();
                NeedsRefresh = true;
                _reports.Add(new SimulationReport(SimulationReportKind.SupplyBurnOut, part.Id, i, now));
            }
        }
    }

    private void FindNextBurn()
    {
        var next = long.MaxValue;
        var elements = _circuit.Elements;
        for (var i = 0; i < elements.Length; i++)
            if (!elements[i].IsBurnt && elements[i].Overload is { } overload)
                next = Math.Min(next, overload.BurnsAt);
        var chips = _circuit.Chips;
        for (var i = 0; i < chips.Length; i++)
            if (!chips[i].IsBurnt)
                next = Math.Min(next, chips[i].Overload.BurnsAt);
        var supplies = _circuit.Supplies;
        for (var i = 0; i < supplies.Length; i++)
            if (!supplies[i].IsBurnt)
                next = Math.Min(next, supplies[i].Overload.BurnsAt);
        NextBurn = next;
    }

    private void TakeEvents()
    {
        _writeCount = _delayedCount = _requestCount = 0;
        while (_time.Events.TryDequeueDue(_time.Now, out var due))
        {
            switch (due.Kind)
            {
                case EventKind.Write:
                    var group = (GroupState)due.Target;
                    if (group.IsPending && group.Generation == due.Generation)
                        _writes[_writeCount++] = group;
                    break;
                case EventKind.Delay:
                    var delayed = (ChipState)due.Target;
                    if (delayed.DelayGeneration == due.Generation)
                        _delayed[_delayedCount++] = delayed;
                    break;
                default:
                    var asked = (ChipState)due.Target;
                    if (asked.RequestGeneration == due.Generation)
                        _requests[_requestCount++] = asked;
                    break;
            }
        }
    }

    private void ApplyWrites()
    {
        // All the nets released at this instant keep the voltage they had before any of its writes.
        for (var w = 0; w < _writeCount; w++)
        {
            var group = _writes[w];
            var released = group.Driven & ~group.PendingDriven;
            for (var i = 0; released != 0; i++, released >>= 1)
                if ((released & 1) != 0)
                    _digital.Materialize(group.Pins[i].Net);
        }

        for (var w = 0; w < _writeCount; w++)
        {
            var group = _writes[w];
            group.IsPending = false;
            var changed = (group.Driven ^ group.PendingDriven) | ((group.Value ^ group.PendingValue) & group.PendingDriven);
            group.Value = group.PendingValue;
            group.Driven = group.PendingDriven;
            group.RefreshEntries();
            for (var i = 0; changed != 0; i++, changed >>>= 1)
                if ((changed & 1) != 0)
                    MarkDirty(group.Pins[i].Net);
        }
    }

    private void MarkDirty(Net net)
    {
        if (net.Path is NetPath.Word or NetPath.Own) _digital.MarkDirty(net.Word);
        else if (net.Path == NetPath.Solver) _groups.MarkDirty(net.Group);
    }

    private void Settle()
    {
        _digital.Settle();

        var dirty = _groups.Dirty;
        for (var i = 0; i < dirty.Length; i++)
        {
            var views = _groups.Views(dirty[i]);
            for (var v = 0; v < views.Length; v++)
                _watch.Note(views[v].Net);
            _solver.Solve(dirty[i], _time.Now);
            for (var v = 0; v < views.Length; v++)
            {
                _digital.UpdateBits(views[v].Net);
                _watch.Compare(views[v].Net);
            }
        }
        _groups.ClearDirty();
    }

    /// <summary>Notes what each pin reads and works out the voltage of every net, before anything of the rails or the wiring changes.</summary>
    public void NoteAll()
    {
        var nets = _circuit.Nets;
        for (var n = 0; n < nets.Length; n++)
            _watch.Note(nets[n]);
        for (var n = 0; n < nets.Length; n++)
            _digital.Materialize(nets[n]);
    }

    /// <summary>
    /// Works everything out afresh: rails, chips' power, groups and every net, then compares pin by pin with what was noted.
    /// </summary>
    private void Refresh(bool note)
    {
        if (note) NoteAll();
        NeedsRefresh = false;
        var now = _time.Now;

        _rails.Refresh(now);
        var chips = _circuit.Chips;
        for (var i = 0; i < chips.Length; i++)
            ChipPower.Refresh(chips[i], now);

        _digital.Classify();
        _groups.Build(_rails, now);
        _digital.ClearDirty();

        var nets = _circuit.Nets;
        for (var n = 0; n < nets.Length; n++)
        {
            var net = nets[n];
            if (net.Path is NetPath.Word or NetPath.Own) _digital.ResolveViews(net);
            else if (net.Path == NetPath.Fixed) Fix(net);
        }
        for (var g = 0; g < _groups.Count; g++)
            _solver.Solve(g, now);
        for (var n = 0; n < nets.Length; n++)
            _digital.UpdateBits(nets[n]);
        for (var n = 0; n < nets.Length; n++)
            _watch.Compare(nets[n]);

        for (var i = 0; i < chips.Length; i++)
        {
            if (!chips[i].PowerOnPending) continue;
            _watch.Forget(chips[i]);
            _watch.List(chips[i]);
        }
    }

    /// <summary>The first instant of a new circuit, compared with what was noted in the one before.</summary>
    public void RunFirst()
    {
        _time.Pass++;
        Refresh(note: false);
        Schedule();
        if (Fault is null) Wake();
        FindNextBurn();
    }

    /// <summary>A net the main island holds. Read from another island's ground, the solver of that island says.</summary>
    private void Fix(Net net)
    {
        net.Host.Hold(net.Potential);
        var readers = net.Readers;
        for (var i = 0; i < readers.Length; i++)
        {
            var ground = readers[i].Ground!;
            if (!ground.IsHeld) readers[i].Release(_time.Now);
            else if (ground.Island == 0) readers[i].Hold(net.Potential - ground.Potential);
        }
    }

    /// <summary>A chip is woken once every group that wakes it on change has held still for its delay.</summary>
    private void Schedule()
    {
        for (var i = 0; i < _watch.TouchedCount; i++)
        {
            var chip = _watch.Touched[i];
            chip.IsTouched = false;
            var due = _time.Now;
            var groups = chip.Groups;
            for (var g = 0; g < groups.Length; g++)
                if (groups[g].Wake == WakeOn.Change)
                    due = Math.Max(due, groups[g].LastChange + groups[g].Delay);

            if (due == _time.Now)
            {
                chip.Due = -1;
                _watch.List(chip);
                continue;
            }
            chip.Due = due;
            if (!chip.IsQueued) Queue(chip);
        }
        _watch.TouchedCount = 0;

        for (var i = 0; i < _delayedCount; i++)
        {
            var chip = _delayed[i];
            if (!chip.IsOn) continue;
            chip.IsQueued = false;
            // Too early: an input changed since, so it is put back at its new time.
            if (chip.Due > _time.Now) Queue(chip);
            else if (chip.Due == _time.Now)
            {
                chip.Due = -1;
                _watch.List(chip);
            }
        }

        for (var i = 0; i < _requestCount; i++)
        {
            var chip = _requests[i];
            if (!chip.IsOn) continue;
            chip.TimeUpAt = _time.Pass;
            _watch.List(chip);
        }
        _delayedCount = _requestCount = 0;
    }

    private void Queue(ChipState chip)
    {
        chip.IsQueued = true;
        _time.Events.Enqueue(chip.Due, EventKind.Delay, chip, chip.DelayGeneration);
    }

    private void Wake()
    {
        var listed = _watch.Listed;
        var count = _watch.ListedCount;
        _watch.ListedCount = 0;
        for (var i = 0; i < count; i++)
        {
            var chip = listed[_reverseTies ? count - 1 - i : i];
            chip.IsListed = false;
            if (!chip.IsOn || Fault is not null) continue;
            try
            {
                var pins = new Pins(chip);
                if (chip.PowerOnPending)
                {
                    chip.PowerOnPending = false;
                    chip.Chip.PowerOn(pins);
                }
                chip.Chip.Wake(pins);
            }
            catch (Exception exception)
            {
                Fail(chip, exception);
            }
        }
    }

    public void Fail(ChipState chip, Exception exception)
    {
        if (Fault is not null) return;
        Fault = new PartFault(chip.Part.Id, exception, _time.Now);
        _reports.Add(new SimulationReport(SimulationReportKind.PartFault, chip.Part.Id, 0, _time.Now));
    }
}
