using Electronic.Contract;

namespace Core.Contract;

/// <summary>The extension points of <c>core</c>.</summary>
public static class CorePoints
{
    /// <summary>Also fed by the files of <c>techs/</c>.</summary>
    public static readonly ExtensionPoint<TechData> Techs = new("techs");
}
