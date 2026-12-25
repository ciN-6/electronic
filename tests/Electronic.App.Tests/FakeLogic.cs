using System.Diagnostics.CodeAnalysis;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Builds;
using Electronic.Host.Logic;

namespace Electronic.App.Tests;

/// <summary>
/// A logic that does nothing by itself: it keeps the commands, and shows the build, the run and the events the test says.
/// </summary>
internal sealed class FakeLogic : ILogicChannels
{
    private readonly Queue<LogicEvent> _events = new();
    private Snapshot? _requested;

    public List<Command> Sent { get; } = [];

    public BuildState Build { get; private set; } = new(0, [], []);

    /// <summary>Null while the power is off.</summary>
    public RunState? Run { get; set; }

    public void Place(params PlacedPart[] parts) => Build = new(Build.Version + 1, parts, []);

    public void Change(int id, Func<PlacedPart, PlacedPart> change) =>
        Place([.. Build.Parts.Select(part => part.Id == id ? change(part) : part)]);

    public void Raise(LogicEvent logicEvent) => _events.Enqueue(logicEvent);

    public void Send(Command command) => Sent.Add(command);

    public void RequestSnapshot() => _requested = new(Build, AvailableParts.NoLimit, Run);

    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
    {
        (snapshot, _requested) = (_requested, null);
        return snapshot is not null;
    }

    public bool TryTakeEvent([NotNullWhen(true)] out LogicEvent? logicEvent) => _events.TryDequeue(out logicEvent);
}
