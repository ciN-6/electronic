namespace Electronic.Contract.Testing;

/// <summary>The level of a pin on the <see cref="ChipTestBench"/>.</summary>
public enum PinLevel
{
    Low,
    High,

    /// <summary>Neither: the pin was never driven, or was let go 5 µs ago or more. The chip reads noise.</summary>
    Undefined,
}
