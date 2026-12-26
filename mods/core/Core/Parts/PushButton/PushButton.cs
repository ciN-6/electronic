using Electronic.Contract;

namespace Core.Parts.PushButton;

/// <summary>
/// What the tactile push-button draws over its package: a square black body hiding the DIP's, a screw-like corner at each
/// leg, and the round actuator in the middle, sunk and darker while it is pressed. It has no chip: its legs, its control
/// and its contacts are in <c>push-button.part.json</c>.
/// </summary>
/// <remarks>Brought over from PushButton.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class PushButton : IPart
{
    /// <summary>Where the actuator lies, from pin 1: the bounds of the control in the data.</summary>
    public static readonly PaintRectangle ActuatorBounds = new(-30, -230, 160, 160);

    /// <summary>The square body, from pin 1, between its two rows of legs.</summary>
    public static readonly PaintRectangle BodyBounds = new(-70, -265, 240, 230);

    private static readonly PaintColor Body = new(0x2E, 0x2E, 0x32);
    private static readonly PaintColor BodyEdge = new(0x16, 0x16, 0x18);
    private static readonly PaintColor Corner = new(0xA8, 0xAC, 0xB2);
    private static readonly PaintColor Actuator = new(0x18, 0x18, 0x1A);
    private static readonly PaintColor ActuatorRim = new(0x60, 0x60, 0x66);
    private static readonly PaintColor ActuatorPressed = new(0x0A, 0x0A, 0x0A);

    public void Draw(IPainter painter)
    {
        var pressed = painter.Controls is [1, ..];

        painter.Rectangle(BodyBounds, Body, new PaintStroke(BodyEdge, 10), cornerRadius: 16);
        foreach (var (x, y) in (ReadOnlySpan<(double, double)>)[(BodyBounds.X + 28, BodyBounds.Y + 28), (BodyBounds.Right - 28, BodyBounds.Y + 28), (BodyBounds.X + 28, BodyBounds.Bottom - 28), (BodyBounds.Right - 28, BodyBounds.Bottom - 28)])
            painter.Ellipse(new PaintPoint(x, y), 14, 14, Corner);

        var centre = ActuatorBounds.Centre;
        var radius = ActuatorBounds.Width / 2;
        painter.Ellipse(centre, radius, radius, ActuatorRim);
        painter.Ellipse(centre, pressed ? radius - 22 : radius - 12, pressed ? radius - 22 : radius - 12, pressed ? ActuatorPressed : Actuator);
    }
}
