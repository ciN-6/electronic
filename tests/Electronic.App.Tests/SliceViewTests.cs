using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Electronic.App.Workbenches;
using Electronic.Contract;
using Electronic.Integration.Tests;

namespace Electronic.App.Tests;

/// <summary>
/// The path of the first slice through the real program, with the mouse and the keyboard, from the main menu to the
/// reopened playthrough: the build is <see cref="NopBuild"/> with the clock module the trial tech sells, and as many wires
/// bought as its explanation says. With ELECTRONIC_CAPTURE_DIR set, its pictures are saved there.
/// </summary>
public sealed class SliceViewTests
{
    // The frames the longest wait is given.
    private const int Patience = 600;

    private const int Knob = 0, Press = 0;

    private static readonly IReadOnlyList<PartStep> Parts = NopBuild.Parts(NopBuild.SlowClock);

    [AvaloniaFact]
    public void Followed_from_the_main_menu_the_NOP_build_makes_the_tech_succeed_and_it_stays_so()
    {
        var shipped = CareerPlayer.Shipped.Value;
        using var player = new CareerPlayer();
        var ui = player.Ui;

        // The parts in one go, then the wires.
        player.Press("buy-missing");
        var explanation = CaptureTests.Shipped().Mods.Documents["en"]["techs/hard-wired-nop"];
        player.Buy("wire-standard", NopBuild.WiresToBuy(explanation));

        Build(ui, shipped, step => player.Middle($"stock-{step.Copy.PartId}-{step.Copy.Grade}"), () => player.Show("inventory"));

        Assert.Equal(NopBuild.Wires().Count, ui.Build.Wires.Count);
        Assert.Equal("9 / 9", player.Text("place-resistor-1k"));
        Assert.Equal("3 / 3", player.Text("place-led-red"));
        Assert.Equal("1 / 1", player.Text("place-w65c02s"));
        Assert.False(player.Look<Button>("buy-missing")!.IsEffectivelyEnabled);
        Assert.Equal("0 / 16", player.Text("trial-nop"));

        // Alt on the wire of the clock: its two ends, and nothing else.
        var clock = ui.State.Layout.Wires[NopBuild.Wires().ToList().FindIndex(wire => wire.From == "clock.3")];
        var onWire = clock.Curve.Samples[clock.Curve.Samples.Count / 2];
        ui.Move(ui.OnScreen(onWire), RawInputModifiers.Alt);
        ui.Settle();
        Assert.Equal(["CLK", "PHI2"], ui.Effects.Trace.Pins.Select(pin => pin.Name).Order(StringComparer.Ordinal));
        CaptureTests.Capture(ui.Window, "71-net-trace.png");
        ui.Move(ui.OnScreen(onWire));
        ui.Settle();
        Assert.Empty(ui.Effects.Trace.Pins);

        // Faster than the tick a second the module starts at, then power and a reset.
        Turn(ui, shipped, 3);
        player.Press("PowerSwitch");
        Reset(ui, shipped);

        var seen = new List<string>();
        for (var frame = 0; frame < Patience && !player.Sees("succeeded"); frame++)
        {
            ui.Frame();
            if (player.Look<TextBlock>("trial-nop")?.Text is { } trial && (seen.Count == 0 || seen[^1] != trial))
                seen.Add(trial);
        }

        Assert.True(player.Sees("succeeded"), string.Join(", ", seen));
        // It grew under the player's eyes.
        Assert.True(Units(seen).Count(units => units > 0) >= 8, string.Join(", ", seen));
        Assert.False(player.Sees("trial-nop"));
        Assert.StartsWith("Record: ", player.Text("record-nop"));
        Assert.Equal("A hard-wired NOP: the tech succeeds!", player.Text("AnnouncementText"));
        for (var frame = 0; frame < Patience && Count(ui) != 7; frame++)
            ui.Frame();
        ui.Frame();
        Assert.True(player.Sees("AnnouncementText"));
        CaptureTests.Capture(ui.Window, "71-success.png");

        var record = player.Text("record-nop");
        player.Reopen();

        Assert.True(player.Sees("succeeded"));
        Assert.Equal(record, player.Text("record-nop"));
        Assert.False(player.Sees("trial-nop"));
        Assert.False(player.Sees("AnnouncementText"));
        Assert.Equal(NopBuild.Wires().Count, ui.Build.Wires.Count);
        Assert.Empty(ui.Log);
    }

    [AvaloniaFact]
    public void The_same_build_counts_in_a_Sandbox_which_has_no_Instruction_panel()
    {
        var shipped = CareerPlayer.Shipped.Value;
        using var data = new PlayerData();
        using var run = new Run(data);
        run.NewPlaythrough("Free");
        var ui = run.Ui;
        ui.Settle();

        Build(ui, shipped, step => ui.Line(step.Copy.PartId, step.Copy.Grade), () => { });
        Turn(ui, shipped, 3);
        ui.Press("PowerSwitch");
        ui.Settle();
        Reset(ui, shipped);

        var shown = new List<int>();
        for (var frame = 0; frame < Patience && shown.Count < 20; frame++)
        {
            ui.Frame();
            var count = Count(ui);
            if (shown.Count == 0 || shown[^1] != count)
                shown.Add(count);
        }

        Assert.Contains("0 1 2 3 4 5 6 7 0", string.Join(' ', shown), StringComparison.Ordinal);
        Assert.DoesNotContain(
            run.Window.GetVisualDescendants().OfType<Control>(),
            control => control.Name is "panel-instruction" or "tab-instruction");
        Assert.False(ui.Find<Border>("Announcement").IsVisible);
    }

    /// <summary>Takes each part and places it, then draws each wire.</summary>
    private static void Build(Ui ui, Electronic.Host.Playthrough shipped, Func<PartStep, Point> line, Action show)
    {
        // Between the drawers the whole board is not in sight: one step further.
        ui.Input(window => window.MouseWheel(ui.OnScreen(new(NopBuild.BoardAt.X, NopBuild.BoardAt.Y)), new(0, -1)));
        show();
        foreach (var step in Parts)
            NopViewTests.Place(ui, shipped, step, line(step));
        foreach (var wire in NopBuild.Wires())
            ui.Drag(NopViewTests.End(ui, shipped, Parts, wire.From), NopViewTests.End(ui, shipped, Parts, wire.To));

        ui.Settle();
    }

    private static void Turn(Ui ui, Electronic.Host.Playthrough shipped, int clicks)
    {
        for (var click = 0; click < clicks; click++)
        {
            ui.Click(Control(shipped, "clock-module", Knob));
            ui.Settle();
        }
    }

    private static void Reset(Ui ui, Electronic.Host.Playthrough shipped)
    {
        var button = ui.OnScreen(Control(shipped, "push-button", Press));
        ui.Down(button);
        ui.Wait(2);
        ui.Up(button);
        ui.Settle();
    }

    private static PaintPoint Control(Electronic.Host.Playthrough shipped, string part, int control) =>
        NopViewTests.Origin(shipped, Parts.Single(step => step.Copy.PartId == part))
        + shipped.Parts.Single(each => each.Id == part).Controls[control].Bounds.Centre;

    private static IEnumerable<int> Units(IEnumerable<string> seen) =>
        seen.Select(text => int.Parse(text.Split(' ')[0], CultureInfo.InvariantCulture));

    private static int Count(Ui ui) => ui.Logic.Seen!.Run is { } run
        ? NopBuild.Leds.Select((led, bit) =>
            run.Elements[NopBuild.IdOf(Parts, led)][0].Brightness > 0.5 ? 1 << bit : 0).Sum()
        : -1;
}
