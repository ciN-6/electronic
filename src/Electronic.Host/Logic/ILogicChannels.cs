using System.Diagnostics.CodeAnalysis;
using Electronic.Contract;
using Electronic.Host.Builds;

namespace Electronic.Host.Logic;

/// <summary>What the view is shown.</summary>
public sealed record Snapshot(BuildState Build, AvailableParts Available);

public abstract record LogicEvent;

/// <param name="PlacedId">The id of what the command placed; null when it placed nothing.</param>
public sealed record CommandDone(long Number, int? PlacedId) : LogicEvent;

/// <summary>Nothing changed.</summary>
public sealed record CommandRefused(long Number, Message Reason) : LogicEvent;

/// <summary>The logic cannot go on.</summary>
public sealed record LogicFailed(Message Reason) : LogicEvent;

/// <summary>All that passes between the view and the logic thread.</summary>
public interface ILogicChannels
{
    void Send(Command command);

    void RequestSnapshot();

    bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot);

    bool TryTakeEvent([NotNullWhen(true)] out LogicEvent? logicEvent);
}
