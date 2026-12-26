using System.Diagnostics.CodeAnalysis;
using Electronic.Contract;
using Electronic.Host.Builds;

namespace Electronic.Host.Logic;

/// <summary>What the view is shown.</summary>
/// <param name="Run">What the build shows while it runs; null while the power is off.</param>
public sealed record Snapshot(BuildState Build, AvailableParts Available, RunState? Run = null)
{
    /// <summary>The build as mods read it: the same instance while nothing of it changed, controls aside.</summary>
    public BuildSummary Summary { get; init; } = BuildSummary.Empty;

    /// <summary>What the mods publish: the same instance while nothing was published.</summary>
    public ModStates States { get; init; } = ModStates.None;

    public IPlaythroughState ToState() => new PlaythroughState(Summary, Available, Run is not null, States);
}

/// <summary>What a running build shows.</summary>
/// <param name="Time">Simulated time since the workbench was switched on, in nanoseconds.</param>
/// <param name="Elements">By the id of each placed part that has one-way elements, what they show, averaged since the last snapshot.</param>
public sealed record RunState(long Time, IReadOnlyDictionary<int, IReadOnlyList<ElementLight>> Elements);

public abstract record LogicEvent;

/// <param name="PlacedId">The id of what the command placed; null when it placed nothing.</param>
public sealed record CommandDone(long Number, int? PlacedId) : LogicEvent;

/// <summary>Nothing changed.</summary>
public sealed record CommandRefused(long Number, Message Reason) : LogicEvent;

/// <summary>A mod has something good to say, such as a success.</summary>
public sealed record Announced(Message Announcement) : LogicEvent;

/// <summary>Something of a placed part burnt out. The build in the next snapshot says what.</summary>
public sealed record PartBurntOut(int Id, Message Reason) : LogicEvent;

/// <summary>A part failed, so the workbench switched off. The build is intact, and can be switched on again.</summary>
public sealed record PowerCut(Message Reason) : LogicEvent;

/// <summary>The playthrough is closed: nothing more is applied or saved.</summary>
public sealed record PlaythroughLeft(long Number) : LogicEvent;

/// <summary>The playthrough could not be written. It goes on.</summary>
/// <param name="Number">Of the <see cref="Leave"/> it answers; null for a save of its own.</param>
public sealed record SaveRefused(Message Reason, long? Number = null) : LogicEvent;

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
