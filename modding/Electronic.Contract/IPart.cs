using Electronic.Contract.Chips;

namespace Electronic.Contract;

/// <summary>The code of a part, which the data of the part names.</summary>
public interface IPart
{
    /// <summary>
    /// The chip of one copy of the part, made anew each time the workbench is switched on; null for a part that has none.
    /// Called on the logic thread. Its data then says what the chip needs to run.
    /// </summary>
    IChip? CreateChip() => null;

    /// <summary>
    /// Draws over the package, on the UI thread, never in the simulation. Called again when the build changes or a control
    /// moves, not while it runs.
    /// </summary>
    void Draw(IPainter painter);

    /// <summary>
    /// Draws the light the part gives over everything else, on the UI thread, while the power is on: often, so keep it
    /// short. What it shows comes from <see cref="IPainter.Elements"/>.
    /// </summary>
    void DrawLight(IPainter painter)
    {
    }
}
