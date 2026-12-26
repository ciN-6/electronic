namespace Electronic.Contract;

/// <summary>What sets the rules of a playthrough (ADR-0026). It is called on the logic thread only.</summary>
public interface IGameMode
{
    /// <summary>
    /// Called once for each playthrough, on a new instance, before any saved state is made or read: here a mode takes the
    /// commands it answers and publishes its states. A mode that throws here does not open its playthrough.
    /// </summary>
    void Begin(IPlaythroughContext context)
    {
    }

    /// <summary>How many copies are left, as of now.</summary>
    AvailableParts Available { get; }

    /// <summary>
    /// Hands out and takes back the copies of one change, all or none.
    /// </summary>
    /// <returns>Null when accepted, else why not.</returns>
    Message? Exchange(CopyExchange exchange);

    /// <summary>The main build changed.</summary>
    void BuildChanged();

    void PowerChanged(bool on);
}
