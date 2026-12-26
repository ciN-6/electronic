using Core.Contract;
using Core.Rules;
using Electronic.Contract;

namespace Core.Tests;

/// <summary>What the host would give the Career: its parts, its techs, and what it takes and publishes.</summary>
internal sealed class CareerContext(IReadOnlyList<PartData> parts, IReadOnlyList<TechData> techs, IGameMode mode)
    : IPlaythroughContext
{
    private readonly Dictionary<Type, Func<object, Message?>> _handlers = [];

    public IGameMode Mode => mode;

    public BuildSummary Build => BuildSummary.Empty;

    /// <summary>The last published.</summary>
    public CareerState State { get; private set; } = null!;

    public int SavesAsked { get; private set; }

    public IReadOnlyList<ModItem<T>> Items<T>(ExtensionPoint<T> point) =>
        point.Id == HostPoints.Parts.Id ? (IReadOnlyList<ModItem<T>>)(object)parts.Select(part => new ModItem<PartData>(part.Id, part)).ToList()
        : point.Id == CorePoints.Techs.Id ? (IReadOnlyList<ModItem<T>>)(object)techs.Select(tech => new ModItem<TechData>(tech.Id, tech)).ToList()
        : [];

    public void Handle<TCommand>(Func<TCommand, Message?> handler)
        where TCommand : class => _handlers.Add(typeof(TCommand), command => handler((TCommand)command));

    public void Publish<TState>(TState? state)
        where TState : class => State = (CareerState)(object)state!;

    public void AskToSave() => SavesAsked++;

    public Message? Send(object command) => _handlers[command.GetType()](command);

    public IRunWatch Watch(IRunObserver observer, IReadOnlyList<int> partIds) =>
        throw new NotSupportedException("Nothing runs here.");
}
