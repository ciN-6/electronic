using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Electronic.Contract;
using Electronic.Host.Builds;

namespace Electronic.Host.Logic;

/// <summary>
/// The logic of one playthrough, behind the channels of <see cref="ILogicChannels"/>. <see cref="LogicThread"/> runs it;
/// a test runs its slices itself. Only the channels may be used from another thread.
/// </summary>
/// <remarks>Brought over from LogicLoop.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class LogicLoop : ILogicChannels
{
    private readonly ConcurrentQueue<Command> _commands = new();
    private readonly ConcurrentQueue<LogicEvent> _events = new();
    private readonly Workbench _workbench;
    private readonly string? _modeMod;
    private Snapshot? _published;
    private int _snapshotRequested;
    private bool _failed;

    public LogicLoop(Playthrough playthrough)
    {
        ArgumentNullException.ThrowIfNull(playthrough);
        _workbench = new(playthrough);
        _modeMod = playthrough.ModeMod;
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

    /// <summary>Applies the queued commands, then publishes a snapshot if one was asked for.</summary>
    /// <returns>How long to wait for a command or a request before the next slice: forever while there is nothing to do.</returns>
    public TimeSpan RunSlice()
    {
        if (_workbench.Available is null)
            Guard(_workbench.Open);

        while (_commands.TryDequeue(out var command))
            Guard(() => _events.Enqueue(_workbench.Apply(command)));

        if (Interlocked.Exchange(ref _snapshotRequested, 0) == 1)
        {
            // A mode that never said what is left has nothing to hand out.
            var available = _workbench.Available ?? AvailableParts.Counted([]);
            Volatile.Write(ref _published, new(_workbench.State, available));
        }

        return Timeout.InfiniteTimeSpan;
    }

    private void Fail(Message reason)
    {
        _failed = true;
        _events.Enqueue(new LogicFailed(reason));
    }

    // A game mode that throws leaves an exchange in doubt, so nothing more is applied (ADR-0026).
    private void Guard(Action action)
    {
        if (_failed)
            return;

        try
        {
            action();
        }
        catch (GameModeFailure failure) when (_modeMod is not null)
        {
            var error = failure.InnerException!;
            Fail(LogicMessages.ModeFailed(_modeMod, error.GetType().Name, error.Message));
        }
        catch (Exception thrown)
        {
            var error = thrown is GameModeFailure ? thrown.InnerException! : thrown;
            Fail(LogicMessages.Failed(error.GetType().Name, error.Message));
        }
    }
}
