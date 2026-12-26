using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Saves;
using Electronic.Simulation;

namespace Electronic.Host.Logic;

/// <summary>
/// The logic of one playthrough, behind the channels of <see cref="ILogicChannels"/>. <see cref="LogicThread"/> runs it;
/// a test runs its slices itself. Only the channels may be used from another thread.
/// </summary>
/// <remarks>Brought over from LogicLoop.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class LogicLoop : ILogicChannels
{
    /// <summary>How long a playthrough goes without being saved.</summary>
    public static readonly TimeSpan SaveEvery = TimeSpan.FromMinutes(2);

    private readonly ConcurrentQueue<Command> _commands = new();
    private readonly ConcurrentQueue<LogicEvent> _events = new();
    private readonly Workbench _workbench;
    private readonly PlaythroughHub _hub;
    private readonly string? _modeMod;
    private readonly IReadOnlyDictionary<string, string> _partMods;
    private readonly Dictionary<string, PartData> _parts;
    private readonly TimeProvider _time;
    private readonly Func<ulong> _seeds;

    // Null for a playthrough that is saved nowhere.
    private readonly Saving? _saving;

    private DesktopLayout? _layout;

    // Null while the power is off.
    private PoweredRun? _run;

    // The last one drawn.
    private ulong? _seed;
    private Snapshot? _published;
    private int _snapshotRequested;
    // Left or failed: nothing more is applied or saved.
    private bool _over;

    /// <param name="time">The clock simulated time keeps pace with; the system's unless a test passes its own.</param>
    /// <param name="seeds">Draws the seed of a run at power-on; random unless a test passes its own.</param>
    /// <param name="save">
    /// Writes the playthrough, and says why it could not; null saves nowhere. Only a playthrough made by
    /// <see cref="Playthrough.Start"/> can be saved.
    /// </param>
    public LogicLoop(
        Playthrough playthrough, TimeProvider? time = null, Func<ulong>? seeds = null,
        Func<PlaythroughSave, Message?>? save = null)
    {
        ArgumentNullException.ThrowIfNull(playthrough);
        _workbench = new(playthrough);
        _hub = playthrough.Hub;
        _layout = playthrough.Layout;
        _modeMod = playthrough.ModeMod;
        _partMods = playthrough.PartMods;
        _parts = playthrough.Parts.ToDictionary(part => part.Id, StringComparer.Ordinal);
        _hub.Watches.IsInCircuit = id =>
            _workbench.State.Parts.Any(part => part.Id == id && part.Ghost is null && _parts[part.PartId].Pins.Count > 0);
        _time = time ?? TimeProvider.System;
        _seeds = seeds ?? (() => (ulong)Random.Shared.NextInt64(long.MinValue, long.MaxValue));
        _seed = playthrough.Seed;
        if (save is not null)
        {
            _saving = new(
                playthrough.Capture ?? throw new ArgumentException("This playthrough has no file.", nameof(save)), save, _time);
        }
    }

    /// <summary>Set when a command arrives or a snapshot is asked for, to wake whoever runs the slices.</summary>
    public AutoResetEvent Wake { get; } = new(false);

    public void Send(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _commands.Enqueue(command);
        Wake.Set();
    }

    public void RequestSnapshot()
    {
        Volatile.Write(ref _snapshotRequested, 1);
        Wake.Set();
    }

    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
    {
        snapshot = Interlocked.Exchange(ref _published, null);
        return snapshot is not null;
    }

    public bool TryTakeEvent([NotNullWhen(true)] out LogicEvent? logicEvent) => _events.TryDequeue(out logicEvent);

    /// <summary>
    /// Applies the queued commands, simulates what is owed while the power is on, saves when it is time to, then publishes a
    /// snapshot if one was asked for.
    /// </summary>
    /// <returns>
    /// How long to wait for a command or a request before the next slice: none while simulated time is owed, and no longer
    /// than until the next save; forever while the power is off and nothing is saved.
    /// </returns>
    public TimeSpan RunSlice()
    {
        if (_workbench.Available is null)
            Guard(_workbench.AskAvailable);

        while (_commands.TryDequeue(out var command))
            Handle(command);

        var wait = _run is null ? Timeout.InfiniteTimeSpan : Simulate();

        if (_saving is not null && !_over)
        {
            if (_saving.Due)
                SaveNow();
            var until = _saving.Until;
            if (wait == Timeout.InfiniteTimeSpan || until < wait)
                wait = until;
        }

        while (_hub.Announcements.TryDequeue(out var announcement))
            _events.Enqueue(new Announced(announcement));

        if (Interlocked.Exchange(ref _snapshotRequested, 0) == 1)
        {
            // A mode that never said what is left has nothing to hand out.
            var available = _workbench.Available ?? AvailableParts.Counted([]);
            // Taken back first, so that whether the view took the last one is known for sure.
            var taken = Interlocked.Exchange(ref _published, null) is null;
            Volatile.Write(ref _published, new(_workbench.State, available, _run?.Read(taken))
            {
                Summary = _hub.Build,
                States = _hub.States,
            });
        }

        return wait;
    }

    // Apart from the loop, which would otherwise make the lambda's closure at every slice, command or not.
    private void Handle(Command command)
    {
        // Leaving is still answered, so that whoever asks can close.
        if (_over && command is Leave)
            _events.Enqueue(new PlaythroughLeft(command.Number));
        else
            Guard(() => Apply(command));
    }

    private Message? Save() => _saving?.Save(_workbench.State, _workbench.NextId, _seed, _layout);

    // Not through Guard, for the same reason as Simulate.
    private void SaveNow()
    {
        try
        {
            if (Save() is { } refusal)
                _events.Enqueue(new SaveRefused(refusal));
        }
        catch (Exception thrown)
        {
            Stop(thrown);
        }
    }

    private void Leave(Leave command)
    {
        if (_run is not null)
        {
            EndRun();
            _workbench.PowerChanged(false);
        }

        if (command.Save && Save() is { } refusal)
        {
            _events.Enqueue(new SaveRefused(refusal, command.Number));
            return;
        }

        _over = true;
        _events.Enqueue(new PlaythroughLeft(command.Number));
    }

    // Not through Guard, whose lambda would be made anew at every slice.
    private TimeSpan Simulate()
    {
        try
        {
            var wait = _run!.Advance();
            Settle();
            return _run is null ? Timeout.InfiniteTimeSpan : wait;
        }
        catch (Exception thrown)
        {
            Stop(thrown);
            return Timeout.InfiniteTimeSpan;
        }
    }

    private void Apply(Command command)
    {
        // What was raised since the last slice is heard before a command can drop its watch.
        if (_run is not null)
            Settle();

        if (command is SwitchPower power)
        {
            Switch(power);
            return;
        }

        if (command is Leave leave)
        {
            Leave(leave);
            return;
        }

        if (command is ModCommand mod)
        {
            Route(mod);
            return;
        }

        if (command is KeepLayout keep)
        {
            Keep(keep);
            return;
        }

        var before = _workbench.State;
        _events.Enqueue(_workbench.Apply(command));
        if (_run is null || ReferenceEquals(before, _workbench.State))
            return;

        if (command is SetControl set)
        {
            _run.SetControl(set.Id, set.Control, set.Value);
        }
        else
        {
            _run.Load(_workbench.State);
            _hub.Watches.Start();
        }

        Settle();
    }

    private void Route(ModCommand command)
    {
        var type = command.Payload.GetType();
        if (!_hub.TryFindHandler(type, out var mod, out var handle))
        {
            _events.Enqueue(new CommandRefused(command.Number, LogicMessages.NoHandler(type.Name)));
            return;
        }

        Message? refusal;
        try
        {
            refusal = _hub.Watches.During(WatchTiming.AtOnce, () => handle(command.Payload));
        }
        catch (Exception error)
        {
            throw new HandlerFailure(mod, error);
        }

        if (refusal is not null)
        {
            _events.Enqueue(new CommandRefused(command.Number, refusal));
        }
        else
        {
            // What it did may have changed the copies left.
            _workbench.AskAvailable();
            _events.Enqueue(new CommandDone(command.Number, null));
        }

        // For a watch it started.
        if (_run is not null)
            Settle();
    }

    private void Keep(KeepLayout command)
    {
        var layout = command.Layout.Clamped();
        if (!layout.IsValid())
        {
            _events.Enqueue(new CommandRefused(command.Number, LogicMessages.LayoutRefused()));
            return;
        }

        _layout = layout;
        _events.Enqueue(new CommandDone(command.Number, null));
    }

    private void Switch(SwitchPower command)
    {
        if (command.On == (_run is not null))
        {
            _events.Enqueue(new CommandDone(command.Number, null));
            return;
        }

        if (command.On && _workbench.HasGhosts)
        {
            _events.Enqueue(new CommandRefused(command.Number, BuildMessages.GhostParts()));
            return;
        }

        var run = command.On ? new PoweredRun(_parts, (_seed = _seeds()).Value, _time) : null;
        if (run is null)
            EndRun();
        else
            _hub.Watches.Run = run;

        _workbench.PowerChanged(command.On);
        _events.Enqueue(new CommandDone(command.Number, null));
        _run = run;
        if (_run is null)
            return;

        _run.Load(_workbench.State);
        _hub.Watches.Start();
        Settle();
    }

    private void EndRun()
    {
        _run = null;
        _hub.Watches.DropAll();
        _hub.Watches.Run = null;
    }

    /// <summary>
    /// Keeps what the run burnt, lets the observers that asked to be heard, and cuts the power when a part or an observer
    /// failed.
    /// </summary>
    private void Settle()
    {
        var run = _run!;
        foreach (var report in run.TakeReports())
        {
            var part = _workbench.State.Parts.First(each => each.Id == report.PartId);
            var key = _parts[part.PartId].NameKey;
            var reason = report.Kind switch
            {
                SimulationReportKind.ElementBurnOut => BuildMessages.ElementBurnt(key),
                SimulationReportKind.ChipBurnOut => BuildMessages.ChipBurnt(key),
                SimulationReportKind.SupplyBurnOut => BuildMessages.SupplyBurnt(key),
                _ => throw new NotSupportedException($"No report {report.Kind}."),
            };
            _workbench.Burn(part.Id, report.Kind, report.Index);
            _events.Enqueue(new PartBurntOut(part.Id, reason));
        }

        // What a mode does when it is heard may change the copies left. Only then: asking allocates.
        if (_hub.Watches.Deliver(out var raised))
            _workbench.AskAvailable();

        if (run.Failure is { } failed)
            Cut(PartFailed(failed));
        else if ((raised ?? (run.ObserverFault is { } fault ? RunWatches.Blame(fault) : null)) is { } observer)
            Cut(LogicMessages.ObserverFailed(observer.Mod, observer.Error.GetType().Name, observer.Error.Message));
    }

    private Message PartFailed(PartFailure failure)
    {
        var error = failure.Error;
        var name = _parts[failure.PartId].NameKey;
        var (type, message) = (error.GetType().Name, error.Message);
        return _partMods.TryGetValue(failure.PartId, out var mod)
            ? LogicMessages.PartFailed(mod, name, type, message)
            : LogicMessages.PartFailedUnknown(name, type, message);
    }

    private void Cut(Message reason)
    {
        EndRun();
        _events.Enqueue(new PowerCut(reason));
        _workbench.PowerChanged(false);
    }

    private void Fail(Message reason)
    {
        _over = true;
        EndRun();
        _events.Enqueue(new LogicFailed(reason));
    }

    // A game mode that throws leaves an exchange in doubt, so nothing more is applied (ADR-0026).
    private void Guard(Action action)
    {
        if (_over)
            return;

        try
        {
            action();
        }
        catch (Exception thrown)
        {
            Stop(thrown);
        }
    }

    private void Stop(Exception thrown)
    {
        if (thrown is GameModeFailure { InnerException: { } blamed } && _modeMod is not null)
        {
            Fail(LogicMessages.ModeFailed(_modeMod, blamed.GetType().Name, blamed.Message));
            return;
        }

        if (thrown is SavedStateFailure { InnerException: { } fault } failure)
        {
            Fail(LogicMessages.StateFailed(failure.Mod, fault.GetType().Name, fault.Message));
            return;
        }

        if (thrown is HandlerFailure { Mod: { } guilty, InnerException: { } cause })
        {
            Fail(LogicMessages.HandlerFailed(guilty, cause.GetType().Name, cause.Message));
            return;
        }

        var error = thrown is GameModeFailure or HandlerFailure ? thrown.InnerException! : thrown;
        Fail(LogicMessages.Failed(error.GetType().Name, error.Message));
    }
}

/// <summary>The handler of a command threw.</summary>
/// <param name="mod">Null for the program's mode.</param>
internal sealed class HandlerFailure(string? mod, Exception error) : Exception(error.Message, error)
{
    public string? Mod { get; } = mod;
}
