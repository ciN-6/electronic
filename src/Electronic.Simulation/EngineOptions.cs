namespace Electronic.Simulation;

/// <summary>Other ways of doing the same work, for the tests to check that they give the same results.</summary>
internal sealed record EngineOptions
{
    /// <summary>Whether the nets of a pin group lie side by side in memory, to be read at once.</summary>
    public bool GroupNets { get; init; } = true;

    /// <summary>Whether every net but the rails goes to the solver.</summary>
    public bool SolveEveryNet { get; init; }

    /// <summary>Whether the events of one instant come out last first, and chips are woken in the reverse order.</summary>
    public bool ReverseTies { get; init; }

    /// <summary>
    /// The passes of the solver that flip every wrong element together before it flips one at a time, which is sure to end.
    /// </summary>
    public int PassesFlippingAll { get; init; } = 8;
}
