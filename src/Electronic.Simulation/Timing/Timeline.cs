namespace Electronic.Simulation.Timing;

/// <summary>Where the run is in time, and what is to come.</summary>
internal sealed class Timeline(bool reverseTies)
{
    /// <summary>
    /// An instant that never comes: the run stops 1 ns short of it, and what would fall later is put there, so that a
    /// chip may well ask to be woken in that long.
    /// </summary>
    public const long Never = long.MaxValue;

    /// <summary>Simulated time, in nanoseconds.</summary>
    public long Now { get; set; }

    /// <summary>
    /// One more for each pass over an instant. An edge holds for one pass: an instant gets a second one when a control moves
    /// after its chips were woken.
    /// </summary>
    public long Pass { get; set; } = 1;

    public EventQueue Events { get; } = new(reverseTies);

    /// <summary>This long after an instant, <see cref="Never"/> at most.</summary>
    public static long After(long time, long nanoseconds) => time < Never - nanoseconds ? time + nanoseconds : Never;
}
