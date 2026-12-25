using Electronic.Contract;

namespace Electronic.App.Workbenches;

/// <summary>
/// Where a package puts its body, in thousandths of an inch from the part's origin; its pins are where
/// <see cref="PinLayout"/> says.
/// </summary>
/// <remarks>Brought over from PackageGeometry.cs in V1 (6502-builder, c25b817).</remarks>
internal static class PackageGeometry
{
    private const int Pitch = Package.PinPitchMils;

    /// <summary>Where the pins of a part planted nowhere are, its origin at <paramref name="origin"/>.</summary>
    public static PaintPoint[] Pins(Package package, PaintPoint origin)
    {
        var pins = PinLayout.Offsets(package);
        for (var i = 0; i < pins.Length; i++)
            pins[i] += origin;
        return pins;
    }

    /// <summary>
    /// The rectangle the part's body covers; for a part with two leads, around the leads at <paramref name="pins"/>, for a
    /// board, around its holes.
    /// </summary>
    public static PaintRectangle Body(PartData data, IReadOnlyList<PaintPoint> pins)
    {
        switch (data.Package)
        {
            case DipPackage dip:
                var rows = dip.Width.RowSpacingMils();
                return new(-Pitch / 2.0, -rows + 45, dip.PinCount / 2 * Pitch, rows - 90);
            case ModulePackage module:
                return new(-Pitch, -7 * Pitch, (module.PinCount + 1) * Pitch, 7 * Pitch - 60);
            case TwoLeadPackage when pins.Count == 2:
                return PaintRectangle.Between(pins[0], pins[1]).Inflate(60);
        }

        if (data.Holes.Count == 0)
            return new(-Pitch, -Pitch, 2 * Pitch, 2 * Pitch);

        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (var hole in data.Holes)
        {
            left = Math.Min(left, hole.X);
            top = Math.Min(top, hole.Y);
            right = Math.Max(right, hole.X);
            bottom = Math.Max(bottom, hole.Y);
        }

        return new PaintRectangle(left, top, right - left, bottom - top).Inflate(1.5 * Pitch);
    }
}
