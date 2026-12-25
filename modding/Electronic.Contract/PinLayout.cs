namespace Electronic.Contract;

/// <summary>
/// Where a package puts its pins, from the origin of the part, when it is planted nowhere: a DIP's pin 1 bottom left,
/// the numbering going right along the bottom row and back along the top one; a module's pins in a row; two leads from
/// the first.
/// </summary>
/// <remarks>Brought over from PinLayout.cs in V1 (6502-builder, c25b817).</remarks>
public static class PinLayout
{
    private const int Pitch = Package.PinPitchMils;

    /// <summary>How far apart two leads are drawn while they are planted nowhere.</summary>
    public const int UnplantedLeadSpan = 4 * Pitch;

    /// <returns>Pin <c>n</c> at index <c>n − 1</c>.</returns>
    public static PaintPoint[] Offsets(Package package)
    {
        ArgumentNullException.ThrowIfNull(package);

        var pins = new PaintPoint[package.PinCount];
        switch (package)
        {
            case DipPackage dip:
                var half = dip.PinCount / 2;
                var rows = dip.Width.RowSpacingMils();
                for (var pin = 1; pin <= dip.PinCount; pin++)
                {
                    pins[pin - 1] = pin <= half
                        ? new((pin - 1) * Pitch, 0)
                        : new((dip.PinCount - pin) * Pitch, -rows);
                }

                break;
            case ModulePackage:
                for (var pin = 1; pin <= pins.Length; pin++)
                    pins[pin - 1] = new((pin - 1) * Pitch, 0);
                break;
            case TwoLeadPackage:
                pins[1] = new(UnplantedLeadSpan, 0);
                break;
        }

        return pins;
    }
}
