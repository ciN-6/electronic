using Electronic.Contract;

namespace Electronic.Host;

/// <summary>
/// The game mode of a playthrough whose mods bring none (ADR-0026): no limit, nothing to win. It answers through the same
/// interface as any other.
/// </summary>
public sealed class DefaultMode : IGameMode
{
    public AvailableParts Available => AvailableParts.NoLimit;

    public Message? Exchange(CopyExchange exchange) => null;

    public void BuildChanged()
    {
    }

    public void PowerChanged(bool on)
    {
    }
}
