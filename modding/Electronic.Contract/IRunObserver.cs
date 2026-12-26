namespace Electronic.Contract;

/// <summary>
/// What a mod watches placed parts with (ADR-0030). It only reads: a run is the same with and without it. One that throws
/// switches the workbench off.
/// </summary>
public interface IRunObserver
{
    /// <summary>The watch starts.</summary>
    void Begin(in ObservedParts parts);

    /// <summary>
    /// Called in the simulation loop, last in an instant at which a level or a voltage of a watched pin, or a current of a
    /// watched element, changed: once, however much changed. It should allocate nothing.
    /// </summary>
    void Observe(in ObservedParts parts);

    /// <summary>
    /// Called between two slices, once however often <see cref="ObservedParts.Raise"/> was: there the observer may allocate and act.
    /// </summary>
    void Raised();
}
