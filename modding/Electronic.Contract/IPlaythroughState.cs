namespace Electronic.Contract;

/// <summary>What the view reads of a playthrough at one moment, as panels do. It never changes.</summary>
public interface IPlaythroughState
{
    BuildSummary Build { get; }

    AvailableParts Available { get; }

    bool IsPowered { get; }

    /// <returns>Null when nobody publishes a state of this type.</returns>
    T? Find<T>()
        where T : class;

    /// <returns>0 when nobody publishes it; it grows at each publication.</returns>
    long VersionOf<T>()
        where T : class;
}
