using System.Globalization;
using Electronic.Contract;
using Electronic.Contract.Chips;

namespace Core.Parts;

/// <summary>
/// The clock module: a small ready-made board plugged into the breadboard by a three-pin connector (GND, +5 V, CLK). It
/// draws its board, and on it the frequency knob with a tick for each position (those its grade does not open dimmed) and the
/// frequency it runs at, the run/step switch, the step button, and the names of its pins, never translated. It shows its
/// controls as the build holds them. Its pins, controls and grades are in <c>clock-module.part.json</c>.
/// </summary>
/// <remarks>Brought over from ClockModuleDrawing.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class ClockModule : IPart
{
    /// <summary>The starting grade, and how many positions of the selector the data opens to it: up to 10 Hz.</summary>
    public const string SlowGrade = "slow";

    public const int SlowPositions = 4;

    /// <summary>Where the frequency knob lies, from pin 1.</summary>
    public static readonly PaintRectangle KnobBounds = new(-400, -900, 400, 400);

    /// <summary>Where the run/step switch lies, from pin 1.</summary>
    public static readonly PaintRectangle SwitchBounds = new(100, -900, 300, 180);

    /// <summary>Where the step button lies, from pin 1.</summary>
    public static readonly PaintRectangle ButtonBounds = new(100, -620, 300, 300);

    private static readonly PaintRectangle Board = new(-440, -940, 880, 880);
    private static readonly PaintColor Green = new(0x1E, 0x5C, 0x3A);
    private static readonly PaintColor GreenEdge = new(0x14, 0x40, 0x28);
    private static readonly PaintColor Knob = new(0x2A, 0x2A, 0x2E);
    private static readonly PaintColor KnobEdge = new(0x10, 0x10, 0x12);
    private static readonly PaintColor Silkscreen = new(0xF0, 0xF0, 0xE8);
    private static readonly PaintColor Dimmed = new(0x7A, 0x9A, 0x88);
    private static readonly PaintColor Button = new(0xD0, 0x38, 0x30);
    private static readonly PaintColor ButtonPressed = new(0x80, 0x20, 0x1C);
    private static readonly PaintColor Track = new(0x14, 0x30, 0x22);
    private static readonly PaintColor Lever = new(0xE0, 0xE0, 0xD8);

    private const double KnobRadius = 150;
    private const double SweepDegrees = 270;

    public IChip CreateChip() => new ClockModuleChip();

    public void Draw(IPainter painter)
    {
        // Its board is wider than the row of its pins: it carries the controls.
        painter.Rectangle(Board, Green, new PaintStroke(GreenEdge, 10), cornerRadius: 30);

        var controls = painter.Controls;
        int Value(int control) => control < controls.Count ? controls[control] : 0;

        DrawKnob(painter, Value(ClockModuleChip.Frequency), painter.Grade);
        DrawSwitch(painter, Value(ClockModuleChip.StepMode) == 1);
        DrawButton(painter, Value(ClockModuleChip.Step) == 1);

        string[] pins = ["GND", "+5V", "CLK"];
        for (var pin = 0; pin < pins.Length; pin++)
            painter.Text(PaintText.Raw(pins[pin]), new PaintPoint(pin * Package.PinPitchMils, -120), 40, Silkscreen, TextAlignment.Centre);
    }

    private static void DrawKnob(IPainter painter, int position, string grade)
    {
        var positions = ClockModuleChip.Frequencies.Length;
        var open = grade == SlowGrade ? SlowPositions : positions;
        var shown = Math.Clamp(position, 0, open - 1);
        var centre = new PaintPoint(KnobBounds.Centre.X, KnobBounds.Y + 200);

        for (var tick = 0; tick < positions; tick++)
        {
            var colour = tick < open ? Silkscreen : Dimmed;
            painter.Line(At(centre, Angle(tick), KnobRadius + 15), At(centre, Angle(tick), KnobRadius + 45), new PaintStroke(colour, 14, RoundCaps: true));
        }

        painter.Ellipse(centre, KnobRadius, KnobRadius, Knob, new PaintStroke(KnobEdge, 12));
        painter.Line(At(centre, Angle(shown), 30), At(centre, Angle(shown), KnobRadius - 25), new PaintStroke(Silkscreen, 22, RoundCaps: true));

        var frequency = string.Create(CultureInfo.InvariantCulture, $"{ClockModuleChip.Frequencies[shown]} Hz");
        painter.Text(PaintText.Raw(frequency), new PaintPoint(centre.X, KnobBounds.Bottom - 15), 60, Silkscreen, TextAlignment.Centre);
    }

    private static void DrawSwitch(IPainter painter, bool step)
    {
        var bounds = SwitchBounds;
        painter.Text(PaintText.Raw("RUN"), new PaintPoint(bounds.X + 60, bounds.Y + 30), 40, step ? Dimmed : Silkscreen, TextAlignment.Centre);
        painter.Text(PaintText.Raw("STEP"), new PaintPoint(bounds.Right - 60, bounds.Y + 30), 40, step ? Silkscreen : Dimmed, TextAlignment.Centre);

        var track = new PaintRectangle(bounds.X + 20, bounds.Y + 80, bounds.Width - 40, 80);
        painter.Rectangle(track, Track, new PaintStroke(KnobEdge, 8), cornerRadius: 40);
        var lever = new PaintRectangle(step ? track.Right - 120 : track.X, track.Y, 120, track.Height);
        painter.Rectangle(lever, Lever, new PaintStroke(KnobEdge, 8), cornerRadius: 40);
    }

    private static void DrawButton(IPainter painter, bool pressed)
    {
        var centre = new PaintPoint(ButtonBounds.Centre.X, ButtonBounds.Y + 130);
        painter.Rectangle(new PaintRectangle(centre.X - 115, centre.Y - 115, 230, 230), Knob, new PaintStroke(KnobEdge, 8), cornerRadius: 20);
        var radius = pressed ? 80 : 90;
        painter.Ellipse(centre, radius, radius, pressed ? ButtonPressed : Button, new PaintStroke(KnobEdge, 8));
        painter.Text(PaintText.Raw("STEP"), new PaintPoint(centre.X, ButtonBounds.Bottom - 15), 40, Silkscreen, TextAlignment.Centre);
    }

    /// <summary>The angle of a position, in degrees clockwise from straight up: the positions sweep from −135° to 135°.</summary>
    private static double Angle(int position) => -SweepDegrees / 2 + position * SweepDegrees / (ClockModuleChip.Frequencies.Length - 1);

    private static PaintPoint At(PaintPoint centre, double degrees, double radius)
    {
        var radians = degrees * Math.PI / 180;
        return new PaintPoint(centre.X + radius * Math.Sin(radians), centre.Y - radius * Math.Cos(radians));
    }
}
