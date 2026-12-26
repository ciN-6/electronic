using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Electronic.Contract;
using Electronic.Host.Logic;

namespace Electronic.App.Workbenches;

/// <summary>A layer of the workbench, drawn by code in the workbench's coordinates (thousandths of an inch).</summary>
/// <remarks>Brought over from Layers.cs in V1 (6502-builder, c25b817).</remarks>
internal abstract class WorkbenchLayer : Control
{
    protected WorkbenchLayer()
    {
        IsHitTestVisible = false;
        ClipToBounds = false;
    }

    public sealed override void Render(DrawingContext context)
    {
        using (context.PushTransform(Matrix.CreateScale(Camera.PixelsPerMil, Camera.PixelsPerMil)))
            Draw(context);
    }

    protected abstract void Draw(DrawingContext context);
}

/// <summary>The table the breadboards lie on: a faint line every inch.</summary>
internal sealed class GridLayer : WorkbenchLayer
{
    private const double Extent = 200_000;
    private static readonly ImmutablePen GridPen = new(new ImmutableSolidColorBrush(Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF)), 6);

    protected override void Draw(DrawingContext context)
    {
        for (var at = -Extent; at <= Extent; at += 1000)
        {
            context.DrawLine(GridPen, new Point(at, -Extent), new Point(at, Extent));
            context.DrawLine(GridPen, new Point(-Extent, at), new Point(Extent, at));
        }
    }
}

/// <summary>The build. Drawn again when it changes, or when a zoom makes pins' names appear or go.</summary>
internal sealed class BuildLayer : WorkbenchLayer
{
    private MessageFormatter? _formatter;
    private BuildPainter? _painter;
    private WorkbenchLayout _layout = WorkbenchLayout.Empty;
    private double _zoom = 1;

    public void Attach(MessageFormatter formatter, DrawingFailed failed) =>
        (_formatter, _painter) = (formatter, new(failed));

    public void Show(WorkbenchLayout layout, double zoom)
    {
        var before = _zoom;
        _zoom = zoom;
        if (layout == _layout && !layout.Parts.Any(part =>
                PinLabels.Has(part.Data) && PinLabels.AreLegible(part.Data, before) != PinLabels.AreLegible(part.Data, zoom)))
            return;

        _layout = layout;
        InvalidateVisual();
    }

    protected override void Draw(DrawingContext context)
    {
        // A part's drawing that threw may have drawn half: draw again, that part as its package alone.
        if (_painter?.Draw(new DrawingContextPainter(context, _formatter!, _zoom * Camera.PixelsPerMil), _layout, _zoom) == true)
            Dispatcher.UIThread.Post(InvalidateVisual);
    }
}

/// <summary>The light the parts give while the power is on. Drawn again when what runs shows something else.</summary>
internal sealed class LightLayer : WorkbenchLayer
{
    private MessageFormatter? _formatter;
    private LightPainter? _painter;
    private WorkbenchLayout _layout = WorkbenchLayout.Empty;
    private double _zoom = 1;

    /// <summary>What it draws the light of; null while the power is off.</summary>
    public RunState? Run { get; private set; }

    public void Attach(MessageFormatter formatter, DrawingFailed failed) =>
        (_formatter, _painter) = (formatter, new(failed));

    public void Show(WorkbenchLayout layout, RunState? run, double zoom)
    {
        // Off, it stays empty whatever the build and the zoom.
        if (ReferenceEquals(run, Run) && (run is null || (layout == _layout && zoom == _zoom)))
            return;

        (_layout, Run, _zoom) = (layout, run, zoom);
        InvalidateVisual();
    }

    protected override void Draw(DrawingContext context)
    {
        if (Run is { } run
            && _painter?.Draw(new DrawingContextPainter(context, _formatter!, _zoom * Camera.PixelsPerMil), _layout, run) == true)
            Dispatcher.UIThread.Post(InvalidateVisual);
    }
}

/// <summary>The smoke of a part that burnt out, <paramref name="Age"/> seconds ago.</summary>
internal sealed record Smoke(int Id, double Age);

/// <summary>The smoke rising from the parts that just burnt out.</summary>
internal sealed class SmokeLayer : WorkbenchLayer
{
    private MessageFormatter? _formatter;
    private WorkbenchLayout _layout = WorkbenchLayout.Empty;
    private double _zoom = 1;

    public IReadOnlyList<Smoke> Shown { get; private set; } = [];

    public void Attach(MessageFormatter formatter) => _formatter = formatter;

    public void Show(WorkbenchLayout layout, IReadOnlyList<Smoke> smokes, double zoom)
    {
        if (smokes.Count == 0 && Shown.Count == 0)
            return;

        (_layout, Shown, _zoom) = (layout, smokes, zoom);
        InvalidateVisual();
    }

    protected override void Draw(DrawingContext context)
    {
        if (_formatter is null)
            return;

        var painter = new DrawingContextPainter(context, _formatter, _zoom * Camera.PixelsPerMil);
        foreach (var smoke in Shown)
        {
            if (_layout.Part(smoke.Id) is { } part)
                BurnOutPainter.DrawSmoke(painter, part.Bounds, smoke.Age);
        }
    }
}

/// <summary>The placement preview, if any. Drawn again only when what it shows changes.</summary>
internal sealed class PreviewLayer : WorkbenchLayer
{
    private MessageFormatter? _formatter;
    private PreviewPainter? _painter;
    private double _zoom = 1;

    public PlacementPreview? Preview { get; private set; }

    public void Attach(MessageFormatter formatter, DrawingFailed failed) =>
        (_formatter, _painter) = (formatter, new(failed));

    public void Show(PlacementPreview? preview, double zoom)
    {
        var same = preview is null ? Preview is null : preview.LooksLike(Preview);
        if (same && zoom == _zoom)
            return;

        (Preview, _zoom) = (preview, zoom);
        InvalidateVisual();
    }

    protected override void Draw(DrawingContext context)
    {
        if (Preview is { } preview
            && _painter?.Draw(new DrawingContextPainter(context, _formatter!, _zoom * Camera.PixelsPerMil), preview, _zoom) == true)
            Dispatcher.UIThread.Post(InvalidateVisual);
    }
}

/// <summary>What the effects layer shows.</summary>
/// <param name="Selection">The outline around the part selected, or the path of the wire selected.</param>
/// <param name="Hovered">The hole or pin under the pointer.</param>
internal sealed record Effects(
    double Zoom, IReadOnlyList<PaintPoint>? Selection, PaintPoint? Hovered, (PaintPoint From, PaintPoint To)? WireInProgress,
    PinTag? HoveredPin)
{
    /// <summary>The outline of the part a panel points at.</summary>
    public IReadOnlyList<IReadOnlyList<PaintPoint>>? Pointed { get; init; }

    /// <summary>The names of the pins pointed at.</summary>
    public IReadOnlyList<PinTag> PointedPins { get; init; } = [];

    /// <summary>The Net under the pointer while Alt is held.</summary>
    public NetTrace Trace { get; init; } = NetTrace.None;
}

/// <summary>The hole under the pointer, the wire being drawn, the selection, the Net trace, the name of the pin under the pointer.</summary>
internal sealed class EffectsLayer : WorkbenchLayer
{
    private static readonly PaintColor Highlight = new(0x1E, 0x78, 0xE0);

    private MessageFormatter? _formatter;

    public Effects Shown { get; private set; } = new(1, null, null, null, null);

    public void Attach(MessageFormatter formatter) => _formatter = formatter;

    public void Show(Effects effects)
    {
        Shown = effects;
        InvalidateVisual();
    }

    protected override void Draw(DrawingContext context)
    {
        if (_formatter is null)
            return;

        var painter = new DrawingContextPainter(context, _formatter, Shown.Zoom * Camera.PixelsPerMil);
        if (Shown.Selection is { Count: > 1 } selection)
        {
            var builder = new PaintPathBuilder(selection[0]);
            for (var i = 1; i < selection.Count; i++)
                builder.LineTo(selection[i]);
            painter.Path(builder.Build(), null, new(Highlight, 14, RoundCaps: true));
        }

        foreach (var pointed in Shown.Pointed ?? [])
        {
            var builder = new PaintPathBuilder(pointed[0]);
            for (var i = 1; i < pointed.Count; i++)
                builder.LineTo(pointed[i]);
            painter.Path(builder.Build(), Highlight.WithAlpha(0x40), new(Highlight, 24, RoundCaps: true));
        }

        if (Shown.WireInProgress is { } wire)
        {
            // Along the same curve as a wire of the build.
            painter.Path(WireCurve.Between(wire.From, wire.To).ToPath(), null, new(Highlight.WithAlpha(0xC0), 24, RoundCaps: true));
            painter.Ellipse(wire.From, 30, 30, null, new(Highlight, 8));
            painter.Ellipse(wire.To, 30, 30, null, new(Highlight, 8));
        }

        if (Shown.Hovered is { } hovered)
            painter.Ellipse(hovered, 30, 30, null, new(Highlight, 8));
        DrawNetTrace(painter, Shown.Trace);
        foreach (var named in Shown.PointedPins)
            PinLabels.DrawTag(painter, named, Shown.Zoom);
        if (Shown.HoveredPin is { } pin)
            PinLabels.DrawTag(painter, pin, Shown.Zoom);
    }

    private static void DrawNetTrace(IPainter painter, NetTrace trace)
    {
        foreach (var wire in trace.Wires)
        {
            var builder = new PaintPathBuilder(wire[0]);
            for (var i = 1; i < wire.Count; i++)
                builder.LineTo(wire[i]);
            painter.Path(builder.Build(), null, new(Highlight.WithAlpha(0xB0), 30, RoundCaps: true));
        }

        foreach (var hole in trace.Holes)
            painter.Ellipse(hole, 32, 32, Highlight.WithAlpha(0x60), new(Highlight, 8));

        foreach (var pin in trace.Pins)
        {
            // The pin's ring, then its name on a plate, at a size that reads on a part drawn small.
            painter.Ellipse(pin.At, 44, 44, null, new(Highlight, 12));
            if (pin.Name.Length == 0)
                continue;
            var width = 40 + 46 * pin.Name.Length;
            var plate = new PaintRectangle(pin.At.X - width / 2.0, pin.At.Y - 190, width, 110);
            painter.Rectangle(plate, new(0x10, 0x20, 0x40), new(Highlight, 8), cornerRadius: 20);
            painter.Text(
                PaintText.Raw(pin.Name), new(pin.At.X, plate.Y + plate.Height / 2), 80, new(0xFF, 0xFF, 0xFF),
                Electronic.Contract.TextAlignment.Centre);
        }
    }
}
