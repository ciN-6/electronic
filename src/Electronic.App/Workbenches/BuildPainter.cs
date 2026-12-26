using Electronic.Contract;

namespace Electronic.App.Workbenches;

/// <summary>A part's drawing threw: the part is drawn as its package alone from then on.</summary>
internal delegate void DrawingFailed(PartData data, Exception error);

/// <summary>Draws a part: its package, then its own drawing over it.</summary>
internal sealed class DrawnPart(DrawingFailed failed)
{
    private readonly HashSet<string> _failed = [];

    /// <returns>Whether the drawing threw this time: what it drew before is on the painter, so the caller draws again.</returns>
    /// <param name="controls">Where each control is set; all at 0 when the part is not in the build.</param>
    public bool Draw(IPainter workbench, PartData data, string grade, PaintPoint origin, IReadOnlyList<PaintPoint> pins,
        IReadOnlyList<int>? controls = null)
    {
        var painter = new PartPainter(workbench, data, origin, pins, grade, controls);
        var drawsItself = data.Part is not null && !_failed.Contains(data.Id);
        PackagePainter.Draw(painter, data, marked: !drawsItself);
        if (!drawsItself)
            return false;

        try
        {
            data.Part!.Draw(painter);
            return false;
        }
        catch (Exception error)
        {
            _failed.Add(data.Id);
            failed(data, error);
            return true;
        }
    }
}

/// <summary>
/// Draws a build: each part, its burn mark if it burnt out and its pins' names once legible, then the wires. A ghost
/// part or wire is drawn as such.
/// </summary>
/// <remarks>Brought over from BuildPainter.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class BuildPainter(DrawingFailed failed)
{
    private readonly DrawnPart _parts = new(failed);

    /// <returns>Whether a part's drawing threw this time, so the caller draws again.</returns>
    public bool Draw(IPainter workbench, WorkbenchLayout layout, double zoom = 1)
    {
        var threw = false;
        foreach (var part in layout.Parts)
        {
            if (part.Part.Ghost is not null)
            {
                GhostPainter.Part(workbench, part.Data, part.Origin, part.Pins);
                continue;
            }

            threw |= _parts.Draw(workbench, part.Data, part.Part.Grade, part.Origin, part.Pins, part.Controls);
            if (part.Part.IsBurntOut)
                BurnOutPainter.DrawMark(workbench, part.Bounds);
            PinLabels.Draw(workbench, part.Data, part.Origin, part.Pins, zoom);
        }

        foreach (var wire in layout.Wires)
        {
            if (wire.Wire.Ghost is null)
                PackagePainter.Wire(workbench, wire.Curve, wire.Wire.Id);
            else
                GhostPainter.Wire(workbench, wire.Curve);
        }

        return threw;
    }
}
