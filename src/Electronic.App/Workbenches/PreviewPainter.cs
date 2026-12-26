using Electronic.Contract;

namespace Electronic.App.Workbenches;

/// <summary>
/// Draws a placement preview as the part will look once placed, the holes it goes in marked, and covered in red when it
/// cannot go there.
/// </summary>
/// <remarks>Brought over from PreviewPainter.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class PreviewPainter(DrawingFailed failed)
{
    private static readonly PaintColor Free = new(0x1E, 0x78, 0xE0);
    public static readonly PaintColor Blocked = new(0xE0, 0x30, 0x30);

    private readonly DrawnPart _parts = new(failed);

    /// <returns>Whether a part's drawing threw this time, so the caller draws again.</returns>
    public bool Draw(IPainter workbench, PlacementPreview preview, double zoom = 1)
    {
        var threw = DrawOne(workbench, preview, zoom);
        // What a part moved carries is drawn over it, as it lies over it in the build.
        foreach (var carried in preview.CarriedParts)
            threw |= DrawOne(workbench, carried, zoom);
        return threw;
    }

    private bool DrawOne(IPainter workbench, PlacementPreview preview, double zoom)
    {
        var threw = false;
        if (preview.Data.Package is WirePackage)
            PackagePainter.Wire(workbench, WireCurve.Between(preview.Pins[0], preview.Pins[1]), preview.Id);
        else if (preview.IsGhost)
            GhostPainter.Part(workbench, preview.Data, preview.Origin, preview.Pins);
        else
            threw = _parts.Draw(workbench, preview.Data, preview.Grade, preview.Origin, preview.Pins);

        PinLabels.Draw(workbench, preview.Data, preview.Origin, preview.Pins, zoom);

        if (preview.IsBlocked)
            Cover(workbench, preview);

        foreach (var hole in preview.Holes)
        {
            var taken = preview.TakenHoles.Contains(hole);
            workbench.Ellipse(hole, taken ? 44 : 30, taken ? 44 : 30, taken ? Blocked : null, new(taken ? Blocked : Free, 10));
        }

        return threw;
    }

    private static void Cover(IPainter workbench, PlacementPreview preview)
    {
        if (preview.Data.Package is WirePackage or TwoLeadPackage)
        {
            workbench.Line(preview.Pins[0], preview.Pins[1], new(Blocked.WithAlpha(0xB0), 60, RoundCaps: true));
            return;
        }

        var body = PackageGeometry.Body(preview.Data, [.. preview.Pins.Select(pin => pin - preview.Origin)]);
        workbench.Rectangle(
            body with { X = body.X + preview.Origin.X, Y = body.Y + preview.Origin.Y },
            Blocked.WithAlpha(0x90), new(Blocked, 14), cornerRadius: 12);
    }
}
