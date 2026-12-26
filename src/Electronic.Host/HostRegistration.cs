using Electronic.Contract;

namespace Electronic.Host;

/// <summary>
/// The host's own points, which the program gives the loader as its class: they open before any mod registers, by the
/// same path as a mod's.
/// </summary>
public sealed class HostRegistration : IModClass
{
    internal const string ModesFolder = "modes";

    public void Register(IModRegistry registry)
    {
        registry.Open(HostPoints.Parts, "parts", new PartReader());
        registry.Open(HostPoints.GameModes, ModesFolder, new GameModeReader());
        registry.Open(HostPoints.SavedStates);
    }
}
