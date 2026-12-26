using System.Diagnostics.CodeAnalysis;
using Electronic.Contract;
using Electronic.Host.Saves;

namespace Electronic.Host.Logic;

/// <summary>The logic thread: a plain thread running the slices of a <see cref="LogicLoop"/> (ADR-0007, ADR-0026).</summary>
/// <remarks>Brought over from LogicThread.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class LogicThread : ILogicChannels, IDisposable
{
    private readonly LogicLoop _loop;
    private readonly Thread _thread;
    private volatile bool _stopping;

    /// <param name="save">As for <see cref="LogicLoop"/>: called on the logic thread.</param>
    public LogicThread(Playthrough playthrough, Func<PlaythroughSave, Message?>? save = null)
    {
        _loop = new LogicLoop(playthrough, save: save);
        _thread = new Thread(Run) { IsBackground = true, Name = "Logic" };
        _thread.Start();
    }

    public void Send(Command command) => _loop.Send(command);

    public void RequestSnapshot() => _loop.RequestSnapshot();

    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot) => _loop.TryTakeSnapshot(out snapshot);

    public bool TryTakeEvent([NotNullWhen(true)] out LogicEvent? logicEvent) => _loop.TryTakeEvent(out logicEvent);

    /// <summary>Stops the thread after its current slice and waits for it. It saves nothing: <see cref="Leave"/> does.</summary>
    public void Dispose()
    {
        if (_stopping)
            return;

        _stopping = true;
        _loop.Wake.Set();
        _thread.Join();
        _loop.Wake.Dispose();
    }

    private void Run()
    {
        while (!_stopping)
        {
            var wait = _loop.RunSlice();
            if (wait != TimeSpan.Zero && !_stopping)
                _loop.Wake.WaitOne(wait);
        }
    }
}
