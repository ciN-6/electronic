namespace Electronic.Simulation;

/// <summary>What a voltage counts as to a chip.</summary>
public enum Level
{
    Low,
    High,
    Undefined,
}

/// <summary>A net as the host sees it, counted from the minus terminal of the first supply.</summary>
/// <param name="Volts">Its voltage; for a floating net, the last one it had.</param>
/// <param name="Level">By the thresholds of the chips on it, <see cref="Level.Undefined"/> when they would not agree.</param>
/// <param name="IsFloating">Whether nothing holds it at a voltage.</param>
public readonly record struct NetReading(double Volts, Level Level, bool IsFloating);
