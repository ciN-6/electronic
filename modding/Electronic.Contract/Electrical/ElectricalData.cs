namespace Electronic.Contract.Electrical;

/// <summary>
/// What a part is to the circuit: its pins and what joins them. The engine reads nothing else of a part; how it looks, what
/// it is called and what it costs are elsewhere. Elements, contacts and supplies name pins by their numbers, and each is known
/// by its rank in its list.
/// </summary>
public sealed record ElectricalData
{
    /// <summary>Its pins, each number once.</summary>
    public required IReadOnlyList<PinData> Pins { get; init; }

    /// <summary>What its chip needs to run; <see langword="null"/> for a part with no chip.</summary>
    public ChipPowerData? Power { get; init; }

    /// <summary>The voltages between which its chip reads 0, 1 or neither.</summary>
    public Thresholds Thresholds { get; init; } = Thresholds.Cmos;

    /// <summary>The resistances between its pins.</summary>
    public IReadOnlyList<ResistorData> Resistors { get; init; } = [];

    /// <summary>The elements that let current through one way only, such as an LED.</summary>
    public IReadOnlyList<OneWayElementData> OneWayElements { get; init; } = [];

    /// <summary>How many controls it has. Its chip and its contacts name them by rank, from 0.</summary>
    public int ControlCount { get; init => field = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(ControlCount), value, "0 or more."); }

    /// <summary>What joins two pins while a control is set for it.</summary>
    public IReadOnlyList<ContactData> Contacts { get; init; } = [];

    /// <summary>The fixed voltages it holds between two pins.</summary>
    public IReadOnlyList<SupplyData> Supplies { get; init; } = [];
}

/// <summary>What a pin is to the circuit.</summary>
public enum PinKind
{
    /// <summary>The terminal of an element, a contact or a supply, or a pin joined to nothing.</summary>
    Passive,

    /// <summary>A pin the chip reads and never drives.</summary>
    Input,

    /// <summary>A pin the chip may drive or release, and may read.</summary>
    Output,

    /// <summary>Where the chip takes its supply voltage.</summary>
    Power,

    /// <summary>What the chip counts its voltages from.</summary>
    Ground,
}

/// <summary>One pin of a part.</summary>
public sealed record PinData
{
    /// <param name="number">Its number in the datasheet, from 1.</param>
    /// <param name="kind">What it is to the circuit.</param>
    public PinData(int number, PinKind kind)
    {
        Number = Limits.Positive(number, nameof(number));
        Kind = kind;
    }

    public int Number { get; }

    public PinKind Kind { get; }

    /// <summary>For an output, the resistance behind which it holds its level, in ohms.</summary>
    public double OutputOhms { get; init => field = Limits.Positive(value, nameof(OutputOhms)); } = 50;
}

/// <summary>
/// The supply voltage a chip needs between its power and ground pins. Below the minimum it is off. Above the maximum, or
/// reversed, it does not run either, and burns out after 0.5 s of simulated time (ADR-0017).
/// </summary>
public sealed record ChipPowerData
{
    public ChipPowerData(double minVolts, double maxVolts)
    {
        MinVolts = Limits.Positive(minVolts, nameof(minVolts));
        MaxVolts = Limits.Positive(maxVolts, nameof(maxVolts));
        ArgumentOutOfRangeException.ThrowIfLessThan(maxVolts, minVolts);
    }

    public double MinVolts { get; }

    public double MaxVolts { get; }
}

/// <summary>
/// What a chip makes of the voltage of a pin, counted from its own ground: 0 up to <see cref="LowVolts"/>, 1 from
/// <see cref="HighVolts"/>, an undefined level in between.
/// </summary>
public sealed record Thresholds
{
    public Thresholds(double lowVolts, double highVolts)
    {
        LowVolts = Limits.Positive(lowVolts, nameof(lowVolts));
        HighVolts = Limits.Positive(highVolts, nameof(highVolts));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(highVolts, lowVolts);
    }

    /// <summary>Those of a CMOS chip fed at 5 V: 30 % and 70 % of its supply.</summary>
    public static Thresholds Cmos { get; } = new(1.5, 3.5);

    public double LowVolts { get; }

    public double HighVolts { get; }
}

/// <summary>A resistance between two pins.</summary>
public sealed record ResistorData
{
    public ResistorData(int firstPin, int secondPin, double ohms)
    {
        (FirstPin, SecondPin) = Limits.TwoPins(firstPin, secondPin);
        Ohms = Limits.Positive(ohms, nameof(ohms));
    }

    public int FirstPin { get; }

    public int SecondPin { get; }

    public double Ohms { get; }
}

/// <summary>
/// An element that lets current through from its anode to its cathode only, once the voltage between them passes a threshold:
/// an LED. Past it, it is a resistance.
/// </summary>
public sealed record OneWayElementData
{
    public OneWayElementData(int anodePin, int cathodePin, double thresholdVolts, double ohms)
    {
        (AnodePin, CathodePin) = Limits.TwoPins(anodePin, cathodePin);
        ThresholdVolts = Limits.Positive(thresholdVolts, nameof(thresholdVolts));
        Ohms = Limits.Positive(ohms, nameof(ohms));
    }

    public int AnodePin { get; }

    public int CathodePin { get; }

    public double ThresholdVolts { get; }

    public double Ohms { get; }

    /// <summary>
    /// The most current it stands, in amperes, or <see langword="null"/> for any. Above it an overload builds up by
    /// (current ÷ limit − 1) per simulated second and never goes down; at 1 the element burns out and lets nothing through.
    /// </summary>
    public double? MaxAmperes { get; init => field = value is { } amperes ? Limits.Positive(amperes, nameof(MaxAmperes)) : null; }

    /// <summary>What light it gives; <see langword="null"/> for none.</summary>
    public LightData? Light { get; init; }
}

/// <summary>
/// The brightness a current gives, from 0 to 1: none below <see cref="LitAmperes"/>, then in proportion to the current, full
/// from <see cref="FullAmperes"/>.
/// </summary>
public sealed record LightData
{
    public LightData(double litAmperes, double fullAmperes)
    {
        LitAmperes = Limits.Positive(litAmperes, nameof(litAmperes));
        FullAmperes = Limits.Positive(fullAmperes, nameof(fullAmperes));
        ArgumentOutOfRangeException.ThrowIfLessThan(fullAmperes, litAmperes);
    }

    public double LitAmperes { get; }

    public double FullAmperes { get; }

    public double BrightnessAt(double amperes) => amperes >= LitAmperes ? Math.Min(1, amperes / FullAmperes) : 0;
}

/// <summary>Bare metal that joins two pins while a control of the part is at one of its values, and only then.</summary>
public sealed record ContactData
{
    /// <param name="control">The control, by its rank among those of the part.</param>
    /// <param name="closedAt">The value of the control at which the pins are joined.</param>
    public ContactData(int firstPin, int secondPin, int control, int closedAt = 1)
    {
        (FirstPin, SecondPin) = Limits.TwoPins(firstPin, secondPin);
        ArgumentOutOfRangeException.ThrowIfNegative(control);
        Control = control;
        ClosedAt = closedAt;
    }

    public int FirstPin { get; }

    public int SecondPin { get; }

    public int Control { get; }

    public int ClosedAt { get; }
}

/// <summary>A fixed voltage held between two pins, whatever the current (ADR-0017).</summary>
public sealed record SupplyData
{
    public SupplyData(int plusPin, int minusPin, double volts)
    {
        (PlusPin, MinusPin) = Limits.TwoPins(plusPin, minusPin);
        Volts = Limits.Positive(volts, nameof(volts));
    }

    public int PlusPin { get; }

    public int MinusPin { get; }

    public double Volts { get; }
}

/// <summary>The checks the records above share.</summary>
internal static class Limits
{
    public static double Positive(double value, string name) =>
        value > 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(name, value, "More than 0 and finite.");

    public static int Positive(int value, string name) =>
        value > 0 ? value : throw new ArgumentOutOfRangeException(name, value, "More than 0.");

    public static (int First, int Second) TwoPins(int first, int second) =>
        first != second
            ? (Positive(first, nameof(first)), Positive(second, nameof(second)))
            : throw new ArgumentException($"Pin {first} cannot be both ends.", nameof(second));
}
