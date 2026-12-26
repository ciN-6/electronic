using Core.Contract;
using Core.Rules;
using Core.Techs;
using Electronic.Contract;

namespace Core;

/// <summary>The class of the mod <c>core</c>.</summary>
public sealed class CoreMod : IModClass
{
    public void Register(IModRegistry registry)
    {
        registry.Open(CorePoints.Techs, "techs", new TechReader());
        // Only the Career keeps something: in another mode a state in the file stays as it is.
        registry.Add(HostPoints.SavedStates, "core", new SavedStateData(context => context.Mode as Career));
    }

    public void Check(IModItems items) => TechCheck.Run(items);
}
