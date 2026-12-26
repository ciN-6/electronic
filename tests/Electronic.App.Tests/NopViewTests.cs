using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Electronic.App.Workbenches;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Logic;
using Electronic.Integration.Tests;

namespace Electronic.App.Tests;

/// <summary>
/// The build of the first slice, wired with the mouse alone, with the mods the program ships. With ELECTRONIC_CAPTURE_DIR
/// set, its picture is saved there.
/// </summary>
public sealed class NopViewTests
{
    private const int TenHertz = 3;

    [AvaloniaFact]
    public void Wired_with_the_gestures_and_switched_on_the_three_LEDs_count()
    {
        var (mods, playthrough) = CaptureTests.Shipped();
        var ui = new Ui(playthrough, mods.Texts["en"]);
        var steps = NopBuild.Parts(NopBuild.ClockModule);

        foreach (var step in steps)
            Place(ui, playthrough, step);
        foreach (var wire in NopBuild.Wires())
            ui.Drag(End(ui, playthrough, steps, wire.From), End(ui, playthrough, steps, wire.To));
        ui.Settle();

        // The gestures and the commands come to the same build.
        var expected = NopBuild.Commands(playthrough.Parts, NopBuild.ClockModule).ToList();
        Assert.Equal(
            expected.OfType<PlacePart>().Select(each => (each.Copy, each.Position, string.Join(' ', each.Pins))),
            ui.Build.Parts.Select(part => (new PartCopy(part.PartId, part.Grade), part.Position, string.Join(' ', part.Pins))));
        Assert.Equal(
            expected.OfType<AddWire>().Select(each => (each.From, each.To)), ui.Build.Wires.Select(wire => (wire.From, wire.To)));

        var clock = playthrough.Parts.Single(part => part.Id == "clock-module");
        for (var position = 0; position < TenHertz; position++)
        {
            ui.Click(Origin(playthrough, steps.Single(step => step.Name == "clock")) + clock.Controls[0].Bounds.Centre);
            ui.Settle();
        }

        var power = ui.Find<ToggleButton>("PowerSwitch");
        ui.Click(power.TranslatePoint(new(power.Bounds.Width / 2, power.Bounds.Height / 2), ui.Window)!.Value);

        var shown = new List<int>();
        for (var frame = 0; frame < 60; frame++)
        {
            ui.Frame();
            if (Count() is { } count && (shown.Count == 0 || shown[^1] != count))
                shown.Add(count);
        }

        int[] lap = [0, 1, 2, 3, 4, 5, 6, 7];
        Assert.Equal([.. lap, .. lap, 0], shown.SkipWhile(count => count != 0).Take(17));
        Assert.Empty(ui.Log);

        if (Environment.GetEnvironmentVariable("ELECTRONIC_CAPTURE_DIR") is { Length: > 0 } folder)
        {
            while (Count() != 5)
                ui.Frame();
            ui.Frame();
            Directory.CreateDirectory(folder);
            ui.Window.CaptureRenderedFrame()!.Save(Path.Combine(folder, "nop.png"), new PngBitmapEncoderOptions());
        }

        int? Count() => ui.Logic.Seen!.Run is { } run
            ? NopBuild.Leds.Select((led, bit) => run.Elements[NopBuild.IdOf(steps, led)][0].Brightness > 0.5 ? 1 << bit : 0).Sum()
            : null;
    }

    private static void Place(Ui ui, Playthrough playthrough, PartStep step)
    {
        ui.Click(ui.Line(step.Copy.PartId, step.Copy.Grade));
        if (step.Holes.Count == 2)
            ui.Drag(Hole(playthrough, step.Holes[0]), Hole(playthrough, step.Holes[1]));
        else
        {
            // Held by the middle of its body.
            var data = playthrough.Parts.Single(part => part.Id == step.Copy.PartId);
            ui.Click(Origin(playthrough, step) + PackageGeometry.Body(data, PinLayout.Offsets(data.Package)).Centre);
        }

        ui.Settle();
    }

    private static PaintPoint End(Ui ui, Playthrough playthrough, IReadOnlyList<PartStep> steps, string end) =>
        end.Split('.') is [var part, var pin]
            ? ui.State.Layout.Part(NopBuild.IdOf(steps, part))!.Pins[int.Parse(pin, System.Globalization.CultureInfo.InvariantCulture) - 1]
            : Hole(playthrough, end);

    private static PaintPoint Origin(Playthrough playthrough, PartStep step) =>
        step.Holes.Count == 0 ? new(step.At.X, step.At.Y) : Hole(playthrough, step.Holes[0]);

    private static PaintPoint Hole(Playthrough playthrough, string name)
    {
        var hole = playthrough.Parts.Single(part => part.Id == "breadboard").FindHole(name)!;
        return new(NopBuild.BoardAt.X + hole.X, NopBuild.BoardAt.Y + hole.Y);
    }
}
