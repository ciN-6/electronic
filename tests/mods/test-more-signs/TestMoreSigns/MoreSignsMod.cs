using Electronic.Contract;
using TestSigns.Contract;

namespace TestMoreSigns;

/// <summary>Adds a sign in code, to a point another mod opened.</summary>
public sealed class MoreSignsMod : IModClass
{
    public void Register(IModRegistry registry) =>
        registry.Add(SignPoints.Signs, "detour", new Sign("sign.detour", 1, "yellow", []));
}
