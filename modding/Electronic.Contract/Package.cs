namespace Electronic.Contract;

/// <summary>How the pins of a part sit, which says where it fits on a board.</summary>
/// <remarks>Brought over from Package.cs in V1 (6502-builder, c25b817).</remarks>
public abstract record Package
{
    /// <summary>Between two neighbouring pins or holes, in thousandths of an inch.</summary>
    public const int PinPitchMils = 100;

    private protected Package()
    {
    }

    public abstract int PinCount { get; }
}

/// <summary>
/// Two rows of pins, pin 1 at one end of the first and the numbering going back along the other.
/// </summary>
public sealed record DipPackage : Package
{
    public DipPackage(int pinCount, DipWidth width)
    {
        if (pinCount < 2 || pinCount % 2 != 0)
            throw new ArgumentOutOfRangeException(nameof(pinCount), pinCount, "A DIP has an even number of pins, at least 2.");

        PinCount = pinCount;
        Width = width;
    }

    public override int PinCount { get; }

    public DipWidth Width { get; }
}

/// <summary>The distance between the two rows of a DIP.</summary>
public enum DipWidth
{
    /// <summary>0.3 in, as on a 74HC00.</summary>
    Narrow,

    /// <summary>0.6 in, as on a W65C02S.</summary>
    Wide,
}

public static class DipWidthExtensions
{
    public static int RowSpacingMils(this DipWidth width) => width switch
    {
        DipWidth.Narrow => 300,
        DipWidth.Wide => 600,
        _ => throw new ArgumentOutOfRangeException(nameof(width), width, null),
    };
}

/// <summary>An off-board module reached through a row of pins.</summary>
public sealed record ModulePackage : Package
{
    public ModulePackage(int pinCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pinCount);
        PinCount = pinCount;
    }

    public override int PinCount { get; }
}

/// <summary>No pins; it holds other parts in its holes, such as a breadboard.</summary>
public sealed record BoardPackage : Package
{
    public override int PinCount => 0;
}

/// <summary>Two leads, planted from one hole to another, such as a resistor.</summary>
public sealed record TwoLeadPackage : Package
{
    /// <param name="maxSpan">How far apart the leads reach, in pin pitches; null for no limit.</param>
    public TwoLeadPackage(int? maxSpan = null)
    {
        if (maxSpan is < 1)
            throw new ArgumentOutOfRangeException(nameof(maxSpan), maxSpan, "Leads reach at least one pin pitch apart.");

        MaxSpan = maxSpan;
    }

    public override int PinCount => 2;

    public int? MaxSpan { get; }
}

/// <summary>A wire: no pins of its own, two ends that plug into holes or onto pins.</summary>
public sealed record WirePackage : Package
{
    public override int PinCount => 0;
}
