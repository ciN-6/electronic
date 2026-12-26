namespace Core.Contract;

/// <summary>
/// A continuous check run on the build while it is running (ADR-0030). It is an item of
/// <see cref="CorePoints.Validations"/>, its id the id of the item: the same instance serves every playthrough, so it
/// keeps nothing of one.
/// </summary>
public interface IValidation
{
    /// <summary>The id of the part it watches the build through.</summary>
    string InterfacePart { get; }

    /// <summary>
    /// Whether one judge reads every copy of the interface part on the main build, in the order of the build, instead of
    /// one judge for each copy.
    /// </summary>
    bool WatchesEveryCopy { get; }

    /// <summary>How many work units in a row make a trial complete.</summary>
    int TrialLength { get; }

    /// <summary>What is measured over a complete trial.</summary>
    IReadOnlyList<Metric> Metrics { get; }

    IJudge CreateJudge();
}
