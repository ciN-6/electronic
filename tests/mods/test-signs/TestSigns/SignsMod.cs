using Electronic.Contract;
using TestSigns.Contract;

namespace TestSigns;

/// <summary>Opens the point of signs, fed by the folder <c>signs/</c>.</summary>
public sealed class SignsMod : IModClass
{
    public void Register(IModRegistry registry) => registry.Open(SignPoints.Signs, "signs", new SignReader());
}
