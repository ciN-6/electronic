namespace Electronic.Contract;

/// <summary>
/// The class a mod names in its manifest. It has a public parameterless constructor, and the host may make several
/// instances of it: loading starts again when a mod is refused.
/// </summary>
public interface IModClass
{
    /// <summary>First pass: opens extension points and adds items. Nothing can be read yet.</summary>
    void Register(IModRegistry registry);

    /// <summary>Second pass, once every mod has registered: checks what the points received. It adds nothing.</summary>
    void Check(IModItems items)
    {
    }
}
