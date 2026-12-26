using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Electronic.App.Workbenches;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Builds;
using Electronic.Host.Logic;

namespace Electronic.App.Tests;

/// <summary>
/// What a running build shows in the window: the power switch, the light of its parts, the mark and the smoke of a burnt
/// part, and what is said of it. Over a logic of the test's own.
/// </summary>
/// <remarks>Brought over from BurnOutViewTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class RunViewTests
{
    private const int LampId = 1, OtherId = 2;

    private readonly FakeLogic _logic = new();

    private Ui Open(Recording? drawing = null)
    {
        var ui = new Ui(
            new Playthrough([.. TestParts.All, TestParts.Lamp(drawing ?? new Recording())], new DefaultMode()), TestParts.Texts,
            _logic);
        _logic.Place(Lamp(LampId, 1000), Lamp(OtherId, 3000));
        ui.Settle();
        return ui;
    }

    private static PlacedPart Lamp(int id, int x) => new(id, "lamp", "standard", new(x, 2000), []);

    private static RunState Running(double brightness, long time = 0) =>
        new(time, new Dictionary<int, IReadOnlyList<ElementLight>> { [LampId] = [new(brightness, 0)] });

    private static void Show(Ui ui)
    {
        ui.Settle();
        ui.Window.CaptureRenderedFrame();
    }

    private static ToggleButton PowerSwitch(Ui ui) => ui.Find<ToggleButton>("PowerSwitch");

    private static Point Middle(Ui ui, Control control) =>
        control.TranslatePoint(new(control.Bounds.Width / 2, control.Bounds.Height / 2), ui.Window)!.Value;

    private static string? Said(Ui ui) =>
        ui.Find<Border>("Notice").IsVisible ? ui.Find<TextBlock>("NoticeText").Text : null;

    private static IReadOnlyList<Smoke> Smokes(Ui ui) => ui.Find<SmokeLayer>("Smokes").Shown;

    [AvaloniaFact]
    public void What_a_mod_announces_shows_for_a_while_apart_from_what_went_wrong()
    {
        var ui = Open();
        var announcement = ui.Find<Border>("Announcement");
        Assert.False(announcement.IsVisible);

        _logic.Raise(new Announced(new("app.power")));
        ui.Settle();

        Assert.True(announcement.IsVisible);
        Assert.Equal("Power", ui.Find<TextBlock>("AnnouncementText").Text);
        Assert.Contains("announcement", announcement.Classes);
        Assert.DoesNotContain("notice", announcement.Classes);
        Assert.Null(Said(ui));

        ui.Wait(MainWindow.AnnouncementTime.TotalSeconds);
        Assert.False(announcement.IsVisible);
    }

    [AvaloniaFact]
    public void The_power_switch_asks_the_logic_and_shows_what_the_last_snapshot_says()
    {
        var ui = Open();
        var toggle = PowerSwitch(ui);
        Assert.Equal("Power", toggle.Content);
        Assert.False(toggle.IsChecked);

        ui.Click(Middle(ui, toggle));
        Assert.True(Assert.IsType<SwitchPower>(Assert.Single(_logic.Sent)).On);
        Assert.False(toggle.IsChecked);

        _logic.Run = Running(0);
        ui.Settle();
        Assert.True(toggle.IsChecked);

        ui.Click(Middle(ui, toggle));
        Assert.False(Assert.IsType<SwitchPower>(_logic.Sent[^1]).On);
        _logic.Run = null;
        ui.Settle();
        Assert.False(toggle.IsChecked);
    }

    [AvaloniaFact]
    public void Space_pans_the_workbench_and_leaves_the_power_switch_alone()
    {
        var ui = Open();
        ui.Click(Middle(ui, PowerSwitch(ui)));
        var start = ui.OnScreen(new(2000, 3000));
        var by = new Vector(40, 25);

        ui.Input(window => window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None));
        ui.Drag(start, start + by);
        ui.Input(window => window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None));

        Assert.Single(_logic.Sent);
        Assert.Equal(start + by, ui.OnScreen(new(2000, 3000)));
        Assert.False(PowerSwitch(ui).Focusable);
    }

    [AvaloniaFact]
    public void While_the_power_is_on_each_part_with_elements_draws_its_light_and_the_build_is_not_drawn_again()
    {
        var drawing = new Recording();
        var ui = Open(drawing);
        ui.Window.CaptureRenderedFrame();
        Assert.Empty(drawing.Lit);
        var drawn = drawing.Drawn.Count;

        _logic.Run = Running(0.25);
        Show(ui);
        var lit = Assert.Single(drawing.Lit);
        Assert.Equal([new PaintPoint(0, 0), new PaintPoint(400, 0)], lit.Pins);
        Assert.Equal("standard", lit.Grade);
        Assert.Empty(lit.Controls);
        Assert.Equal([new ElementLight(0.25, 0)], lit.Elements);

        _logic.Run = Running(1, time: 100);
        Show(ui);
        Assert.Equal([new ElementLight(1, 0)], drawing.Lit[^1].Elements);
        Assert.Equal(2, drawing.Lit.Count);
        Assert.Equal(drawn, drawing.Drawn.Count);

        _logic.Run = null;
        Show(ui);
        Assert.Equal(2, drawing.Lit.Count);
    }

    [AvaloniaFact]
    public void A_light_that_throws_is_logged_once_then_skipped()
    {
        var drawing = new Recording { LightFails = true };
        var ui = Open(drawing);

        foreach (var time in new[] { 0, 100, 200 })
        {
            _logic.Run = Running(1, time);
            Show(ui);
        }

        Assert.Single(drawing.Lit);
        var line = Assert.Single(ui.Log);
        Assert.Contains("lamp", line);
        Assert.Contains("no light", line);
    }

    [AvaloniaFact]
    public void A_burnt_part_keeps_a_mark_on_its_body_and_no_smoke_when_it_comes_back_burnt()
    {
        var ui = Open();
        IEnumerable<PaintPoint> Marks()
        {
            var painter = new RecordingPainter();
            new BuildPainter((_, _) => { }).Draw(painter, ui.State.Layout);
            return painter.Ellipses.Where(ellipse => ellipse.Fill is { A: 0x55 }).Select(ellipse => ellipse.Centre);
        }

        Assert.Empty(Marks());
        _logic.Change(LampId, part => part with { BurntElements = [0] });
        _logic.Change(OtherId, part => part with { IsChipBurnt = true });
        ui.Settle();

        Assert.Equal([new PaintPoint(1200, 2000), new PaintPoint(3200, 2000)], Marks());
        Assert.Empty(Smokes(ui));
    }

    [AvaloniaFact]
    public void A_part_that_burns_out_smokes_for_a_few_seconds_of_the_window_clock()
    {
        var ui = Open();
        _logic.Run = Running(1);
        ui.Settle();

        _logic.Raise(new PartBurntOut(LampId, new("test.burnt")));
        ui.Frame();
        Assert.Equal((LampId, 0.0), (Assert.Single(Smokes(ui)).Id, Smokes(ui)[0].Age));
        ui.Wait(1);
        ui.Window.CaptureRenderedFrame();
        Assert.Equal(1.0, Assert.Single(Smokes(ui)).Age, 3);
        ui.Wait(BurnOutPainter.SmokeSeconds);

        Assert.Empty(Smokes(ui));
    }

    [AvaloniaFact]
    public void Switching_off_ends_the_smoke()
    {
        var ui = Open();
        _logic.Run = Running(1);
        ui.Settle();
        _logic.Raise(new PartBurntOut(LampId, new("test.burnt")));
        ui.Frame();
        Assert.Single(Smokes(ui));

        _logic.Run = null;
        ui.Settle();

        Assert.Empty(Smokes(ui));
    }

    [AvaloniaFact]
    public void A_burnt_part_and_a_cut_of_the_power_are_said_for_longer_than_a_refusal()
    {
        var ui = Open();
        var longer = MainWindow.NoticeTime - MainWindow.RefusalTime;
        Assert.True(longer > TimeSpan.Zero);

        _logic.Raise(new PartBurntOut(LampId, new("test.burnt")));
        ui.Frame();
        Assert.Equal("The lamp burnt out.", Said(ui));
        ui.Wait(MainWindow.RefusalTime.TotalSeconds);

        // A second one goes below the first, and each has its whole time.
        _logic.Raise(new PowerCut(new("test.cut")));
        _logic.Raise(new CommandRefused(1, new("refused.none-left")));
        ui.Frame();
        Assert.Equal("The lamp burnt out.\nA part failed: the power is off.", Said(ui));
        Assert.Equal("No copy is left.", ui.Find<TextBlock>("RefusalText").Text);
        ui.Wait(MainWindow.RefusalTime.TotalSeconds);
        Assert.False(ui.Find<Border>("Refusal").IsVisible);
        Assert.Equal("A part failed: the power is off.", Said(ui));
        ui.Wait(longer.TotalSeconds);

        Assert.Null(Said(ui));
    }
}
