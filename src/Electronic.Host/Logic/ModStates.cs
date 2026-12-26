using Electronic.Contract;

namespace Electronic.Host.Logic;

/// <summary>What the mods publish at one moment. It never changes: a publication makes another.</summary>
public sealed class ModStates
{
    private readonly Dictionary<Type, (object State, long Version)> _states;

    private ModStates(Dictionary<Type, (object, long)> states) => _states = states;

    public static ModStates None { get; } = new([]);

    /// <returns>Null when nobody publishes a state of this type.</returns>
    public T? Find<T>()
        where T : class => _states.TryGetValue(typeof(T), out var found) ? (T)found.State : null;

    /// <returns>0 when nobody publishes it.</returns>
    public long VersionOf<T>()
        where T : class => _states.GetValueOrDefault(typeof(T)).Version;

    internal ModStates With(Type type, object state, long version) =>
        new(new(_states) { [type] = (state, version) });

    internal ModStates Without(Type type)
    {
        if (!_states.ContainsKey(type))
            return this;

        var rest = new Dictionary<Type, (object, long)>(_states);
        rest.Remove(type);
        return new(rest);
    }
}

/// <summary>A snapshot as the contract shows it to panels.</summary>
internal sealed class PlaythroughState(BuildSummary build, AvailableParts available, bool isPowered, ModStates states)
    : IPlaythroughState
{
    public BuildSummary Build => build;

    public AvailableParts Available => available;

    public bool IsPowered => isPowered;

    public T? Find<T>()
        where T : class => states.Find<T>();

    public long VersionOf<T>()
        where T : class => states.VersionOf<T>();
}
