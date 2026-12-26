using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Electronic.App.Workbenches;
using Electronic.Contract;

namespace Electronic.App.Panels;

/// <summary>A part drawn as on the workbench, scaled to fit whatever room it is given.</summary>
internal sealed class PartView : Control
{
    private readonly PartData _data;
    private readonly MessageFormatter _formatter;
    private readonly PaintPoint[] _pins;
    private readonly PaintRectangle _body;
    private readonly DrawnPart _drawn;

    public PartView(PartData data, MessageFormatter formatter, Action<string> log)
    {
        _data = data;
        _formatter = formatter;
        _pins = PackageGeometry.Pins(data.Package, default);
        _body = PackageGeometry.Body(data, _pins).Inflate(Package.PinPitchMils / 2.0);
        _drawn = new((part, error) => log(formatter.Format(new(
            "app.drawing-failed", MessageArgument.Raw("part", part.Id),
            MessageArgument.Raw("type", error.GetType().Name), MessageArgument.Raw("message", error.Message)))));
        ClipToBounds = true;
    }

    // Its size at the zoom of the workbench, shrunk to the room there is.
    protected override Size MeasureOverride(Size availableSize)
    {
        var natural = new Size(_body.Width, _body.Height) * Camera.PixelsPerMil;
        var scale = Math.Min(1, Math.Min(availableSize.Width / natural.Width, availableSize.Height / natural.Height));
        return natural * scale;
    }

    public override void Render(DrawingContext context)
    {
        var scale = Math.Min(Bounds.Width / _body.Width, Bounds.Height / _body.Height);
        if (scale <= 0 || !double.IsFinite(scale))
            return;

        var left = (Bounds.Width - _body.Width * scale) / 2 - _body.X * scale;
        var top = (Bounds.Height - _body.Height * scale) / 2 - _body.Y * scale;
        using (context.PushTransform(new Matrix(scale, 0, 0, scale, left, top)))
        {
            var painter = new DrawingContextPainter(context, _formatter, scale);
            _drawn.Draw(painter, _data, _data.Grades[0].Id, default, _pins);
        }
    }
}
