using Core.Contract;
using Core.Rules;
using Electronic.Contract;

namespace Core.Tests;

/// <summary>What the host would give the Career: its parts, its techs, and what it takes and publishes.</summary>
internal sealed class CareerContext(
    IReadOnlyList<PartData> parts, IReadOnlyList<TechData> techs, IGameMode mode,
    IReadOnlyDictionary<string, IValidation>? validations = null)
    : IPlaythroughContext
{
    private readonly Dictionary<Type, Func<object, Message?>> _handlers = [];

    public IGameMode Mode => mode;

    public BuildSummary Build { get; set; } = BuildSummary.Empty;

    /// <summary>Those asked for and not dropped, with the ids watched.</summary>
    public List<Watched> Watches { get; } = [];

    public int Published { get; private set; }

    /// <summary>The last published.</summary>
    public CareerState State { get; private set; } = null!;

    public int SavesAsked { get; private set; }

    public IReadOnlyList<ModItem<T>> Items<T>(ExtensionPoint<T> point) =>
        point.Id == HostPoints.Parts.Id ? (IReadOnlyList<ModItem<T>>)(object)parts.Select(part => new ModItem<PartData>(part.Id, part)).ToList()
        : point.Id == CorePoints.Techs.Id ? (IReadOnlyList<ModItem<T>>)(object)techs.Select(tech => new ModItem<TechData>(tech.Id, tech)).ToList()
        : point.Id == CorePoints.Validations.Id ? (IReadOnlyList<ModItem<T>>)(object)(validations ?? new Dictionary<string, IValidation>())
            .Select(each => new ModItem<IValidation>(each.Key, each.Value)).ToList()
        : [];

    public void Handle<TCommand>(Func<TCommand, Message?> handler)
        where TCommand : class => _handlers.Add(typeof(TCommand), command => handler((TCommand)command));

    public void Publish<TState>(TState? state)
        where TState : class
    {
        State = (CareerState)(object)state!;
        Published++;
    }

    public List<Message> Announced { get; } = [];

    public void Announce(Message message) => Announced.Add(message);

    public void AskToSave() => SavesAsked++;

    public Message? Send(object command) => _handlers[command.GetType()](command);

    public IRunWatch Watch(IRunObserver observer, IReadOnlyList<int> partIds)
    {
        var watched = new Watched(this, observer, partIds);
        Watches.Add(watched);
        return watched;
    }

    /// <summary>A watch as the host would hold it; <see cref="Leds"/> is what its parts show.</summary>
    internal sealed class Watched(CareerContext context, IRunObserver observer, IReadOnlyList<int> partIds) : IRunWatch
    {
        public IReadOnlyList<int> PartIds => partIds;

        public FakeObserved Leds { get; } = new(partIds.Count);

        public void Begin() => observer.Begin(Leds.Parts);

        public void Show(int pattern, long after = 1000)
        {
            Leds.Now += after;
            Leds.Lit = pattern;
            observer.Observe(Leds.Parts);
        }

        /// <summary>What the host does between two slices.</summary>
        public void Deliver()
        {
            if (!Leds.Raised)
                return;

            Leds.Raised = false;
            observer.Raised();
        }

        public void Drop() => context.Watches.Remove(this);
    }
}
