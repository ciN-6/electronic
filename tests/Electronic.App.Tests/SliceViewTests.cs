using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Electronic.App.Explanations;
using Electronic.App.Workbenches;
using Electronic.Contract;
using Electronic.Integration.Tests;

namespace Electronic.App.Tests;

/// <summary>
/// The path of the first slice through the real program, with the mouse and the keyboard, from the main menu to the
/// reopened playthrough: the build is the one the tables of the trial tech's explanation describe. With
/// ELECTRONIC_CAPTURE_DIR set, its pictures are saved there.
/// </summary>
public sealed class SliceViewTests
{
    // Jumper wires the explanation has the player buy, and the frames the longest wait is given.
    private const int Wires = 25, Patience = 600;

    private const int Knob = 0, Press = 0;

    [AvaloniaFact]
    public void Followed_from_the_main_menu_the_explanation_makes_the_tech_succeed_and_it_stays_so()
    {
        var shipped = CareerPlayer.Shipped.Value;
        var tables = Tables(shipped);
        using var player = new CareerPlayer();
        var ui = player.Ui;

        // The parts in one go, then the wires.
        player.Press("buy-missing");
        player.Buy("wire-standard", Wires);

        Build(ui, shipped, tables, step => player.Middle($"stock-{step.Copy.PartId}-{step.Copy.Grade}"), () => player.Show("inventory"));

        Assert.Equal(tables.Wires.Count, ui.Build.Wires.Count);
        Assert.Equal("9 / 9", player.Text("place-resistor-1k"));
        Assert.Equal("3 / 3", player.Text("place-led-red"));
        Assert.Equal("1 / 1", player.Text("place-w65c02s"));
        Assert.False(player.Look<Button>("buy-missing")!.IsEffectivelyEnabled);
        Assert.Equal("0 / 16", player.Text("trial-nop"));

        // Alt on the wire of the clock: its two ends, and nothing else.
        var clock = ui.State.Layout.Wires[tables.Wires.ToList().FindIndex(wire => wire.From == "clock-module.3")];
        var onWire = clock.Curve.Samples[clock.Curve.Samples.Count / 2];
        ui.Move(ui.OnScreen(onWire), RawInputModifiers.Alt);
        ui.Settle();
        Assert.Equal(["CLK", "PHI2"], ui.Effects.Trace.Pins.Select(pin => pin.Name).Order(StringComparer.Ordinal));
        CaptureTests.Capture(ui.Window, "71-net-trace.png");
        ui.Move(ui.OnScreen(onWire));
        ui.Settle();
        Assert.Empty(ui.Effects.Trace.Pins);

        // Faster than the tick a second the module starts at, then power and a reset.
        Turn(ui, shipped, tables, 3);
        player.Press("PowerSwitch");
        Reset(ui, shipped, tables);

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
        for (var frame = 0; frame < Patience && Count(ui, tables) != 7; frame++)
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
        Assert.Equal(tables.Wires.Count, ui.Build.Wires.Count);
        Assert.Empty(ui.Log);
    }

    [AvaloniaFact]
    public void The_same_build_counts_in_a_Sandbox_which_has_no_Instruction_panel()
    {
        var shipped = CareerPlayer.Shipped.Value;
        var tables = Tables(shipped);
        using var data = new PlayerData();
        using var run = new Run(data);
        run.NewPlaythrough("Free");
        var ui = run.Ui;
        ui.Settle();

        Build(ui, shipped, tables, step => ui.Line(step.Copy.PartId, step.Copy.Grade), () => { });
        Turn(ui, shipped, tables, 3);
        ui.Press("PowerSwitch");
        ui.Settle();
        Reset(ui, shipped, tables);

        var shown = new List<int>();
        for (var frame = 0; frame < Patience && shown.Count < 20; frame++)
        {
            ui.Frame();
            var count = Count(ui, tables);
            if (shown.Count == 0 || shown[^1] != count)
                shown.Add(count);
        }

        Assert.Contains("0 1 2 3 4 5 6 7 0", string.Join(' ', shown), StringComparison.Ordinal);
        Assert.DoesNotContain(
            run.Window.GetVisualDescendants().OfType<Control>(),
            control => control.Name is "panel-instruction" or "tab-instruction");
        Assert.False(ui.Find<Border>("Announcement").IsVisible);
    }

    private static ExplanationTables Tables(Electronic.Host.Playthrough shipped)
    {
        var parts = shipped.Parts.ToDictionary(part => part.Id, StringComparer.Ordinal);
        var markdown = CaptureTests.Shipped().Mods.Documents["en"]["techs/hard-wired-nop"];
        return new(parts, ExplanationReader.Read(markdown, id => parts.TryGetValue(id, out var part) ? part.Pins.Count : null));
    }

    /// <summary>Takes each part and places it, then draws each wire.</summary>
    private static void Build(
        Ui ui, Electronic.Host.Playthrough shipped, ExplanationTables tables, Func<PartStep, Point> line, Action show)
    {
        // Between the drawers the whole board is not in sight: one step further.
        ui.Input(window => window.MouseWheel(ui.OnScreen(new(NopBuild.BoardAt.X, NopBuild.BoardAt.Y)), new(0, -1)));
        show();
        foreach (var step in tables.Parts)
            NopViewTests.Place(ui, shipped, step, line(step));
        foreach (var wire in tables.Wires)
        {
            ui.Drag(
                NopViewTests.End(ui, shipped, tables.Parts, wire.From), NopViewTests.End(ui, shipped, tables.Parts, wire.To));
        }

        ui.Settle();
    }

    private static void Turn(Ui ui, Electronic.Host.Playthrough shipped, ExplanationTables tables, int clicks)
    {
        for (var click = 0; click < clicks; click++)
        {
            ui.Click(Control(shipped, tables, "clock-module", Knob));
            ui.Settle();
        }
    }

    private static void Reset(Ui ui, Electronic.Host.Playthrough shipped, ExplanationTables tables)
    {
        var button = ui.OnScreen(Control(shipped, tables, "push-button", Press));
        ui.Down(button);
        ui.Wait(2);
        ui.Up(button);
        ui.Settle();
    }

    private static PaintPoint Control(
        Electronic.Host.Playthrough shipped, ExplanationTables tables, string part, int control) =>
        NopViewTests.Origin(shipped, tables.Parts.Single(step => step.Name == part))
        + shipped.Parts.Single(each => each.Id == part).Controls[control].Bounds.Centre;

    private static IEnumerable<int> Units(IEnumerable<string> seen) =>
        seen.Select(text => int.Parse(text.Split(' ')[0], CultureInfo.InvariantCulture));

    private static int Count(Ui ui, ExplanationTables tables) => ui.Logic.Seen!.Run is { } run
        ? tables.Leds.Select((led, bit) =>
            run.Elements[NopBuild.IdOf(tables.Parts, led)][0].Brightness > 0.5 ? 1 << bit : 0).Sum()
        : -1;
}
