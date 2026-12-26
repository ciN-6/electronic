using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Electronic.App.Workbenches;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Builds;
using Electronic.Host.Logic;

namespace Electronic.App.Tests;

/// <summary>
/// The controls of the parts, operated with the mouse on the workbench, over a logic of the test's own that keeps the
/// commands and shows what the test says.
/// </summary>
/// <remarks>Brought over from ControlGestureTests.cs and ResetViewTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class ControlViewTests
{
    private const int PanelId = 2;
    private const int Pick = 0, RunSwitch = 1, Step = 2;

    private static readonly WorkbenchPoint At = new(1000, 2000);

    // The middle of each control of the test panel.
    private static readonly PaintPoint Selector = new(1060, 1460);
    private static readonly PaintPoint Switch = new(1260, 1460);
    private static readonly PaintPoint Button = new(1460, 1460);

    private readonly FakeLogic _logic = new();
    private readonly Recording _drawing = new();

    private Ui Open(string grade = "fast", params PlacedPart[] under)
    {
        var ui = new Ui(new Playthrough([.. TestParts.All, TestParts.Panel(_drawing)], new DefaultMode()), TestParts.Texts, _logic);
        _logic.Place([.. under, new PlacedPart(PanelId, "panel", grade, At, []) { Controls = [0, 0, 0] }]);
        ui.Settle();
        return ui;
    }

    private IEnumerable<(int Id, int Control, int Value)> Operated =>
        _logic.Sent.OfType<SetControl>().Select(command => (command.Id, command.Control, command.Value));

    /// <summary>A click, and the logic answering it.</summary>
    private void Operate(Ui ui, PaintPoint control)
    {
        var sent = _logic.Sent.Count;
        ui.Click(control);
        foreach (var command in _logic.Sent.Skip(sent).OfType<SetControl>().ToList())
        {
            _logic.Change(command.Id, part =>
                part with { Controls = [.. part.Controls.Select((value, i) => i == command.Control ? command.Value : value)] });
        }

        ui.Settle();
    }

    [AvaloniaTheory]
    [InlineData("fast", new[] { 1, 2, 3, 0 })]
    [InlineData("slow", new[] { 1, 0, 1, 0 })]
    public void A_click_on_a_selector_goes_to_its_next_open_position_and_back_to_the_first_after_the_last(
        string grade, int[] values)
    {
        var ui = Open(grade);

        foreach (var _ in values)
            Operate(ui, Selector);

        Assert.Equal(values.Select(value => (PanelId, Pick, value)), Operated);
        Assert.Equal(values.Length, _logic.Sent.Count);
    }

    [AvaloniaFact]
    public void A_click_on_a_switch_flips_it_and_the_build_is_drawn_with_the_controls_as_they_are_set()
    {
        var ui = Open();

        Operate(ui, Switch);
        ui.Window.CaptureRenderedFrame();
        Assert.Equal([0, 1, 0], _drawing.Drawn[^1]);
        Operate(ui, Switch);

        Assert.Equal([(PanelId, RunSwitch, 1), (PanelId, RunSwitch, 0)], Operated);
    }

    [AvaloniaFact]
    public void A_push_button_is_1_while_held_with_the_power_on_or_off()
    {
        var ui = Open();
        foreach (var run in new RunState?[] { null, new(0, new Dictionary<int, IReadOnlyList<ElementLight>>()) })
        {
            _logic.Run = run;
            _logic.Sent.Clear();

            ui.Down(ui.OnScreen(Button));
            Assert.Equal([(PanelId, Step, 1)], Operated);
            // Held, then let go away from it.
            ui.Move(ui.OnScreen(new(3000, 3000)), RawInputModifiers.LeftMouseButton);
            Assert.Single(Operated);
            ui.Up(new PaintPoint(3000, 3000));

            Assert.Equal([(PanelId, Step, 1), (PanelId, Step, 0)], Operated);
            Assert.Equal(2, _logic.Sent.Count);
        }
    }

    [AvaloniaFact]
    public void A_held_push_button_is_released_by_Escape_a_right_click_or_a_lost_capture()
    {
        var ui = Open();
        IPointer? pointer = null;
        ui.Window.AddHandler(InputElement.PointerPressedEvent, (_, e) => pointer = e.Pointer, handledEventsToo: true);
        Action[] giveUps =
        [
            () => ui.Key(PhysicalKey.Escape),
            () => ui.Down(ui.OnScreen(Button), MouseButton.Right, RawInputModifiers.LeftMouseButton),
            () => ui.Input(_ => pointer!.Capture(null)),
        ];

        foreach (var giveUp in giveUps)
        {
            _logic.Sent.Clear();
            ui.Down(ui.OnScreen(Button));
            giveUp();
            Assert.Equal([(PanelId, Step, 1), (PanelId, Step, 0)], Operated);
            ui.Up(Button);
            Assert.Equal(2, _logic.Sent.Count);
        }
    }

    [AvaloniaFact]
    public void A_control_under_another_part_is_out_of_reach()
    {
        var ui = Open();
        _logic.Place(new PlacedPart(PanelId, "panel", "fast", At, []) { Controls = [0, 0, 0] },
            new PlacedPart(PanelId + 1, "clock", "slow", new(1460, 1660), []));
        ui.Settle();

        ui.Click(Button);

        Assert.Empty(Operated);
        Assert.Equal(new WorkbenchItem(PanelId + 1, IsWire: false), ui.State.Selection.Item);
    }

    [AvaloniaFact]
    public void A_press_on_a_control_neither_selects_nor_moves_the_part()
    {
        var ui = Open();

        ui.Click(Switch);
        Assert.Null(ui.State.Selection.Item);
        ui.Drag(Switch, Switch + new PaintPoint(800, 800));

        Assert.Null(ui.Preview);
        Assert.Equal(2, _logic.Sent.Count);
        Assert.All(_logic.Sent, command => Assert.IsType<SetControl>(command));
    }

    [AvaloniaFact]
    public void Holes_are_out_of_reach_only_where_a_control_covers_them()
    {
        // Its row a runs under the controls.
        var board = new PlacedPart(1, "board", "standard", new(1000, 1160), []);
        var ui = Open(under: board);
        PaintPoint Hole(string name) => new(1000 + TestParts.Board.FindHole(name)!.X, 1160 + TestParts.Board.FindHole(name)!.Y);

        ui.Move(Hole("a3"));
        Assert.Null(ui.Effects.Hovered);
        ui.Drag(Hole("a3"), Hole("j3"));
        Assert.IsType<SetControl>(Assert.Single(_logic.Sent));

        // Under the body, beyond the controls.
        ui.Move(Hole("a7"));
        Assert.Equal(Hole("a7"), ui.Effects.Hovered);
        ui.Drag(Hole("a7"), Hole("j7"));
        Assert.IsType<AddWire>(_logic.Sent[^1]);
    }

    [AvaloniaFact]
    public void With_a_part_in_hand_a_click_on_a_control_places_it_and_operates_nothing()
    {
        var ui = Open();

        ui.Take("module");
        ui.Click(Switch);

        Assert.IsType<PlacePart>(Assert.Single(_logic.Sent));
    }

    [AvaloniaFact]
    public void The_placement_preview_draws_a_part_with_its_controls_at_0()
    {
        var ui = Open();
        _drawing.Drawn.Clear();

        ui.Click(ui.Line("panel", "fast"));
        ui.Move(new PaintPoint(3000, 3000));
        ui.Window.CaptureRenderedFrame();

        Assert.Equal([0, 0, 0], _drawing.Drawn[^1]);
        Assert.Empty(ui.Log);
    }
}
