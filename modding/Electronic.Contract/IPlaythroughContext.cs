namespace Electronic.Contract;

/// <summary>
/// The one way a mod takes part in a playthrough. The host makes one for each mod, which knows the mod's id; it is given
/// to the mod's game mode (<see cref="IGameMode.Begin"/>) and saved state (<see cref="SavedStateData"/>). It is used on
/// the logic thread only.
/// </summary>
public interface IPlaythroughContext
{
    IGameMode Mode { get; }

    /// <summary>Everything the mods loaded at a point: parts, techs, validations.</summary>
    IReadOnlyList<ModItem<T>> Items<T>(ExtensionPoint<T> point);

    /// <summary>The main build as it now is.</summary>
    BuildSummary Build { get; }

    /// <summary>
    /// Takes the commands of one type, found by the exact type of the command. The handler answers with nothing, or with a
    /// refusal, having then changed nothing; one that throws closes the playthrough. Only while the playthrough starts.
    /// </summary>
    /// <exception cref="InvalidOperationException">The type has a handler, or the playthrough has started.</exception>
    void Handle<TCommand>(Func<TCommand, Message?> handler)
        where TCommand : class;

    /// <summary>
    /// Gives the panels an immutable state, found by <typeparamref name="TState"/>; null withdraws it. The first call for a
    /// type claims it, even with null, and is only allowed while the playthrough starts.
    /// </summary>
    /// <exception cref="InvalidOperationException">Another mod publishes this type, or it is claimed too late.</exception>
    void Publish<TState>(TState? state)
        where TState : class;

    /// <summary>
    /// Watches placed parts while the power is on (ADR-0030), given to the observer by their rank in
    /// <paramref name="partIds"/>. A watch may be asked for from <see cref="IGameMode.PowerChanged"/> as the power comes on,
    /// from <see cref="IGameMode.BuildChanged"/> while it is on, from <see cref="IRunObserver.Raised"/> and from a command
    /// handler while it is on. Asked for while the mode is told, it begins once the new circuit is loaded and settled;
    /// otherwise at once.
    /// </summary>
    /// <remarks>
    /// The host drops every watch when the power goes off or the build changes, before it tells the mode; operating a control
    /// keeps them. An observer that throws switches the workbench off, the message naming the mod.
    /// </remarks>
    /// <exception cref="InvalidOperationException">A watch cannot be asked for now.</exception>
    /// <exception cref="ArgumentException">
    /// An id is not that of a part in the running circuit: unknown, a wire, or a part with no pin. Nothing is watched.
    /// </exception>
    IRunWatch Watch(IRunObserver observer, IReadOnlyList<int> partIds);

    /// <summary>
    /// Tells the player something good that happened, such as a success. The program shows it for a while over the
    /// workbench, apart from what went wrong. It keeps nothing of it: a mod says it once.
    /// </summary>
    void Announce(Message message);

    /// <summary>Asks for a save, heard at the end of the current slice.</summary>
    void AskToSave();
}
