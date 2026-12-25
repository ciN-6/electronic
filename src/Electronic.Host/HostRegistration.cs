using Electronic.Contract;

namespace Electronic.Host;

/// <summary>
/// The host's own points, which the program gives the loader as its class: they open before any mod registers, by the
/// same path as a mod's.
/// </summary>
public sealed class HostRegistration : IModClass
{
    public void Register(IModRegistry registry)
    {
        registry.Open(HostPoints.Parts, "parts", new PartReader());
        registry.Open(HostPoints.GameModes, "modes", new GameModeReader());
    }
}
