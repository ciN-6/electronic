namespace Core.Contract;

/// <summary>A complete trial as a metric reads it, in simulated nanoseconds since power-on.</summary>
public readonly record struct TrialMeasure(int WorkUnits, long Start, long End)
{
    public long Duration => End - Start;
}

/// <summary>A measure of how efficiently the build handles a validation, over a complete trial.</summary>
/// <remarks>Brought over from Validation.cs in V1 (6502-builder, c25b817).</remarks>
/// <param name="id">As a success condition names it.</param>
/// <param name="measure">Its value, a finite number; it is called in the simulation loop and should allocate nothing.</param>
public sealed class Metric(string id, Func<TrialMeasure, double> measure)
{
    /// <summary>Work units per simulated second, from the start of the trial to its last work unit.</summary>
    public static Metric WorkUnitsPerSecond { get; } = new(
        "work-units-per-second", trial => trial.Duration > 0 ? trial.WorkUnits * 1e9 / trial.Duration : 0);

    public string Id { get; } = id;

    /// <summary>The key of how one of its values is written, with <c>{value}</c> a number.</summary>
    public string ValueKey => $"metric.{Id}";

    public double Measure(TrialMeasure trial) => measure(trial);
}
