using Electronic.Contract;

namespace Core.Contract;

/// <summary>The extension points of <c>core</c>.</summary>
public static class CorePoints
{
    /// <summary>Also fed by the files of <c>techs/</c>.</summary>
    public static readonly ExtensionPoint<TechData> Techs = new("techs");

    /// <summary>Code only: a mod adds its validation by an id.</summary>
    public static readonly ExtensionPoint<IValidation> Validations = new("validations");
}
