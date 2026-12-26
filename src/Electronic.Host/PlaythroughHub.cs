using Electronic.Contract;
using Electronic.Host.Logic;
using Electronic.Host.Mods;

namespace Electronic.Host;

/// <summary>
/// What the mods of one playthrough share of it, behind the context each is given: who takes which command, what each
/// publishes, the build they read. Used by one thread at a time: whoever opens the playthrough, then the logic thread.
/// </summary>
/// <param name="mods">Null for a playthrough of no mod, which has no items.</param>
internal sealed class PlaythroughHub(IGameMode mode, LoadedMods? mods)
{
    private readonly Dictionary<Type, (string? Mod, Func<object, Message?> Handle)> _handlers = [];
    private readonly Dictionary<Type, (string? Mod, long Version)> _published = [];
    private bool _started;

    public IGameMode Mode { get; } = mode;

    public BuildSummary Build { get; set; } = BuildSummary.Empty;

    /// <summary>Refuses every watch until the logic runs and says when one may be asked.</summary>
    public RunWatches Watches { get; } = new();

    /// <summary>Another instance at each publication only.</summary>
    public ModStates States { get; private set; } = ModStates.None;

    /// <summary>What the mods announced and the view was not told yet.</summary>
    public Queue<Message> Announcements { get; } = [];

    /// <summary>Whether a save was asked for since the last one.</summary>
    public bool Asked { get; set; }

    /// <summary>The first type two claimed: it stays, even if the mod swallows what it threw.</summary>
    public ModClash? Clash { get; private set; }

    /// <param name="mod">Null for the program's own mode.</param>
    public IPlaythroughContext For(string? mod) => new Context(this, mod);

    /// <summary>From now on no command is taken and no type claimed.</summary>
    public void Started() => _started = true;

    public bool TryFindHandler(Type command, out string? mod, out Func<object, Message?> handle)
    {
        var found = _handlers.TryGetValue(command, out var handler);
        (mod, handle) = handler;
        return found;
    }

    private void Handle<TCommand>(string? mod, Func<TCommand, Message?> handler)
        where TCommand : class
    {
        ArgumentNullException.ThrowIfNull(handler);
        var type = typeof(TCommand);
        Starting(type);
        if (_handlers.TryGetValue(type, out var taken))
            throw Clash ??= new(taken.Mod, mod, type, isCommand: true);

        _handlers.Add(type, (mod, command => handler((TCommand)command)));
    }

    private void Publish<TState>(string? mod, TState? state)
        where TState : class
    {
        var type = typeof(TState);
        if (!_published.TryGetValue(type, out var entry))
        {
            Starting(type);
            entry = (mod, 0);
        }
        else if (entry.Mod != mod)
        {
            throw Clash ??= new(entry.Mod, mod, type, isCommand: false);
        }

        if (state is not null)
        {
            entry.Version++;
            States = States.With(type, state, entry.Version);
        }
        else
        {
            States = States.Without(type);
        }

        _published[type] = entry;
    }

    private void Starting(Type type)
    {
        if (_started)
            throw new InvalidOperationException($"{type.Name} is claimed after the playthrough started.");
    }

    private sealed class Context(PlaythroughHub hub, string? mod) : IPlaythroughContext
    {
        public IGameMode Mode => hub.Mode;

        public BuildSummary Build => hub.Build;

        public IReadOnlyList<ModItem<T>> Items<T>(ExtensionPoint<T> point) => hub.ItemsOf(point);

        public void Handle<TCommand>(Func<TCommand, Message?> handler)
            where TCommand : class => hub.Handle(mod, handler);

        public void Publish<TState>(TState? state)
            where TState : class => hub.Publish(mod, state);

        public IRunWatch Watch(IRunObserver observer, IReadOnlyList<int> partIds) => hub.Watches.Ask(mod, observer, partIds);

        public void Announce(Message message)
        {
            ArgumentNullException.ThrowIfNull(message);
            hub.Announcements.Enqueue(message);
        }

        public void AskToSave() => hub.Asked = true;
    }

    private IReadOnlyList<ModItem<T>> ItemsOf<T>(ExtensionPoint<T> point) => mods?.Items(point) ?? [];
}

/// <summary>Two claimed one command, or one type of state.</summary>
/// <param name="first">The mod that had it; null for the program's.</param>
internal sealed class ModClash(string? first, string? second, Type type, bool isCommand)
    : InvalidOperationException($"'{first}' already {(isCommand ? "handles" : "publishes")} {type.Name}, which '{second}' claims too.")
{
    public string? First { get; } = first;

    public string? Second { get; } = second;

    public Type Type { get; } = type;

    public bool IsCommand { get; } = isCommand;
}
