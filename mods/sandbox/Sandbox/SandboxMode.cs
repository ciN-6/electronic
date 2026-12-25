using Electronic.Contract;

namespace Sandbox;

/// <summary>Free play: every part with no limit, nothing to win (ADR-0026).</summary>
public sealed class SandboxMode : IGameMode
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
