using Electronic.Contract;
using Electronic.Contract.Panels;
using Electronic.Host;

namespace Electronic.App;

/// <summary>
/// The points of the program, which the loader is given as its class: the host's, and the panels', which the host may not
/// reference.
/// </summary>
public sealed class AppRegistration : IModClass
{
    public void Register(IModRegistry registry)
    {
        new HostRegistration().Register(registry);
        registry.Open(PanelPoints.Panels);
    }
}
