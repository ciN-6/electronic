namespace Electronic.Contract;

/// <summary>The code of a part, which the data of the part names.</summary>
public interface IPart
{
    /// <summary>
    /// Draws over the package, on the UI thread, never in the simulation.
    /// </summary>
    void Draw(IPainter painter);
}
