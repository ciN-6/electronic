namespace Electronic.Contract;

/// <summary>
/// One observer's watch on parts. It lasts until the power goes off, the build changes or it is dropped.
/// </summary>
public interface IRunWatch
{
    /// <summary>The observer is not called any more, <see cref="IRunObserver.Raised"/> included.</summary>
    void Drop();
}
