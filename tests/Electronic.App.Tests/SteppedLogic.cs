using System.Diagnostics.CodeAnalysis;
using Electronic.Host;
using Electronic.Host.Logic;

namespace Electronic.App.Tests;

/// <summary>
/// The logic thread, run by the test instead of by a thread: a real <see cref="LogicLoop"/> whose slices each frame of the
/// test runs, so a test never waits for the logic to catch up. It keeps what passed through it.
/// </summary>
/// <remarks>Brought over from SteppedLogic.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class SteppedLogic(Playthrough playthrough, TimeProvider clock) : ILogicChannels
{
    private readonly LogicLoop _loop = new(playthrough, clock, seeds: () => 66);

    public List<Command> Sent { get; } = [];

    /// <summary>The last snapshot the view took.</summary>
    public Snapshot? Seen { get; private set; }

    /// <summary>The slices the logic thread would run by now.</summary>
    public void Step()
    {
        while (_loop.RunSlice() == TimeSpan.Zero)
        {
        }
    }

    public void Send(Command command)
    {
        Sent.Add(command);
        _loop.Send(command);
    }

    public void RequestSnapshot() => _loop.RequestSnapshot();

    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
    {
        if (!_loop.TryTakeSnapshot(out snapshot))
            return false;
        Seen = snapshot;
        return true;
    }

    public bool TryTakeEvent([NotNullWhen(true)] out LogicEvent? logicEvent) => _loop.TryTakeEvent(out logicEvent);
}
