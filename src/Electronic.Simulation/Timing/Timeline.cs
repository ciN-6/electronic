namespace Electronic.Simulation.Timing;

/// <summary>Where the run is in time, and what is to come.</summary>
internal sealed class Timeline(bool reverseTies)
{
    /// <summary>Simulated time, in nanoseconds.</summary>
    public long Now { get; set; }

    /// <summary>
    /// One more for each pass over an instant. An edge holds for one pass: an instant gets a second one when a control moves
    /// after its chips were woken.
    /// </summary>
    public long Pass { get; set; } = 1;

    public EventQueue Events { get; } = new(reverseTies);
}
