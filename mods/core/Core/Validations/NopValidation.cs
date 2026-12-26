using Core.Contract;

namespace Core.Validations;

/// <summary>
/// The validation of the trial tech (ADR-0030): it watches the processor step through its addresses, fed <c>NOP</c>, by
/// three LEDs on address lines that count in binary.
/// </summary>
public sealed class NopValidation : IValidation
{
    public const string Id = "nop";

    public string InterfacePart => "led-red";

    public bool WatchesEveryCopy => true;

    /// <summary>Twice through the count.</summary>
    public int TrialLength => 16;

    public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

    public IJudge CreateJudge() => new NopJudge();
}
