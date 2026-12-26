using System.Diagnostics.CodeAnalysis;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Logic;
using Electronic.Host.Saves;

namespace Electronic.App.Tests;

/// <summary>
/// The logic thread, run by the test instead of by a thread: a real <see cref="LogicLoop"/> whose slices each frame of the
/// test runs, so a test never waits for the logic to catch up. It keeps what passed through it.
/// </summary>
/// <remarks>Brought over from SteppedLogic.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class SteppedLogic(
    Playthrough playthrough, TimeProvider clock, Func<PlaythroughSave, Message?>? save = null) : ILogicChannels, IDisposable
{
    private readonly LogicLoop _loop = new(playthrough, clock, seeds: () => 66, save: save);

    public List<Command> Sent { get; } = [];

    /// <summary>The last snapshot the view took.</summary>
    public Snapshot? Seen { get; private set; }

    /// <summary>As the thread of a real one is stopped: nothing may be asked of it after.</summary>
    public bool Disposed { get; private set; }

    public void Dispose() => Disposed = true;

    /// <summary>The slices the logic thread would run by now.</summary>
    public void Step()
    {
        while (!Disposed && _loop.RunSlice() == TimeSpan.Zero)
        {
        }
    }

    public void Send(Command command)
    {
        ObjectDisposedException.ThrowIf(Disposed, this);
        Sent.Add(command);
        _loop.Send(command);
    }

    public void RequestSnapshot()
    {
        ObjectDisposedException.ThrowIf(Disposed, this);
        _loop.RequestSnapshot();
    }

    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
    {
        if (!_loop.TryTakeSnapshot(out snapshot))
            return false;
        Seen = snapshot;
        return true;
    }

    public bool TryTakeEvent([NotNullWhen(true)] out LogicEvent? logicEvent) => _loop.TryTakeEvent(out logicEvent);
}
