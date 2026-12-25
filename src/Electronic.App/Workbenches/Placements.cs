using Electronic.Contract;
using Electronic.Host.Builds;

namespace Electronic.App.Workbenches;

/// <summary>Where a part held over the workbench goes.</summary>
/// <remarks>Brought over from WorkbenchViewModel.cs in V1 (6502-builder, c25b817).</remarks>
internal static class Placements
{
    /// <summary>
    /// Where a board, a DIP or a module held by the middle of its body goes: a DIP or a module snaps to holes near it; any
    /// other, or one held away from holes, lies on the pin pitch's grid.
    /// </summary>
    public static (WorkbenchPoint Position, IReadOnlyList<PlantedPin> Pins) Of(WorkbenchLayout layout, PartData data, PaintPoint at)
    {
        var origin = at - PackageGeometry.Body(data, PinLayout.Offsets(data.Package)).Centre;
        if (data.Package is DipPackage or ModulePackage && layout.SnapPins(data, origin) is { } placement)
            return (placement.Position, placement.Pins);
        return (new(OnGrid(origin.X), OnGrid(origin.Y)), []);
    }

    private static int OnGrid(double mils) => (int)Math.Round(mils / Package.PinPitchMils) * Package.PinPitchMils;
}
