namespace Electronic.Contract;

/// <summary>
/// The main build as a mod reads it: the placed parts and the wires, a wire being a part; ghost parts are left out. It
/// never changes, and another is made only when the build does: operating a control is not a change of the build.
/// </summary>
/// <param name="Version">Grows each time the build changes.</param>
public sealed record BuildSummary(long Version, IReadOnlyList<BuiltPart> Parts)
{
    public static BuildSummary Empty { get; } = new(0, []);
}

/// <param name="Id">That of the part on the workbench, never given twice.</param>
public sealed record BuiltPart(int Id, PartCopy Copy, CopyCondition Condition);
