using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Electronic.App.Workbenches;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Builds;
using Electronic.Host.Logic;

namespace Electronic.App.Tests;

/// <summary>Each gesture of the workbench, driven with the mouse and the keyboard, on the real logic stepped by the test.</summary>
/// <remarks>Brought over from WorkbenchViewTests.cs and WorkbenchTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class WorkbenchViewTests
{
    // Where the test board lies, its first column and top rail.
    private const int BoardX = 500;
    private const int BoardY = 500;

    private static Ui Open(IGameMode? mode = null) => new(TestParts.Playthrough(mode), TestParts.Texts);

    private static PaintPoint Hole(string name)
    {
        var hole = TestParts.Board.FindHole(name)!;
        return new(BoardX + hole.X, BoardY + hole.Y);
    }

    /// <summary>A window with the board down, its holes at <see cref="Hole"/>.</summary>
    private static Ui OpenWithBoard(IGameMode? mode = null)
    {
        var ui = Open(mode);
        PlaceBoard(ui);
        return ui;
    }

    private static void PlaceBoard(Ui ui)
    {
        ui.Take("board");
        // A board is held by the middle of its body.
        ui.Click(new PaintPoint(BoardX + 1450, BoardY + 700));
        ui.Settle();
        Assert.Equal(new WorkbenchPoint(BoardX, BoardY), Assert.Single(ui.Build.Parts).Position);
    }

    private static void PlaceTwoLeads(Ui ui, string partId, string from, string to)
    {
        ui.Take(partId);
        ui.Drag(Hole(from), Hole(to));
        ui.Settle();
    }

    private static IEnumerable<string> Holes(PlacedPart part) => part.Pins.Select(pin => pin.Hole);

    private static PlacedPart Part(Ui ui, string partId) => ui.Build.Parts.Single(part => part.PartId == partId);

    [AvaloniaFact]
    public void With_no_mod_the_workbench_is_empty_and_the_gestures_do_nothing()
    {
        var ui = new Ui(new Playthrough([], new DefaultMode()), new Dictionary<string, string>());

        ui.Click(new PaintPoint(1000, 1000));
        ui.Drag(new PaintPoint(1000, 1000), new PaintPoint(2000, 2000));
        ui.Click(new PaintPoint(1000, 1000), MouseButton.Right, RawInputModifiers.Shift);
        ui.Key(PhysicalKey.Delete);
        ui.Key(PhysicalKey.Escape);
        ui.Settle();

        Assert.Equal("Electronic", ui.Window.Title);
        Assert.Empty(ui.Logic.Sent);
        Assert.Empty(ui.Build.Parts);
        Assert.Equal(0, ui.Find<ItemsControl>("PartsList").ItemCount);
    }

    [AvaloniaFact]
    public void The_Parts_list_names_every_part_and_grade_with_no_limit_and_is_hidden_with_one()
    {
        var free = Open();
        var limited = Open(new CountedMode(1));

        Assert.True(free.Find<Border>("PartsPanel").IsVisible);
        Assert.Equal(
            ["Board", "Broken", "Chip", "Clock — Fast", "Clock — Slow", "LED", "Module", "Resistor", "Wire"],
            free.Find<ItemsControl>("PartsList").Items.Cast<PartLine>().Select(line => line.Name));
        Assert.False(limited.Find<Border>("PartsPanel").IsVisible);
    }

    [AvaloniaFact]
    public void A_click_takes_a_part_previewed_only_over_the_workbench_and_another_click_places_it()
    {
        var ui = Open();

        ui.Take("module");

        Assert.Null(ui.Preview);
        ui.Move(new PaintPoint(1000, 2000));
        Assert.Equal("module", ui.Preview!.Data.Id);
        ui.Move(ui.Line("led"));
        Assert.Null(ui.Preview);

        ui.Click(new PaintPoint(1000, 2000));
        ui.Settle();

        Assert.Equal("module", Assert.Single(ui.Build.Parts).PartId);
        Assert.Null(ui.State.Hand.Part);
        Assert.Null(ui.Preview);
    }

    [AvaloniaFact]
    public void A_second_click_on_the_same_line_puts_the_part_back_and_another_line_swaps()
    {
        var ui = Open();

        ui.Take("led");
        ui.Take("resistor");
        Assert.Equal("resistor", ui.State.Hand.Part!.Id);
        ui.Take("resistor");

        Assert.Null(ui.State.Hand.Part);
    }

    [AvaloniaFact]
    public void A_part_dragged_from_the_list_is_placed_where_it_is_dropped_and_goes_back_off_the_workbench()
    {
        var ui = OpenWithBoard();

        ui.Drag(ui.Line("chip"), ui.Line("led"));
        ui.Settle();
        Assert.Null(ui.State.Hand.Part);
        Assert.Single(ui.Build.Parts);

        ui.DragTo(ui.Line("clock", "fast"), ui.OnScreen(new(2000, 3000)));
        Assert.Equal("clock", ui.Preview!.Data.Id);
        ui.Up(new PaintPoint(2000, 3000));
        ui.Settle();

        Assert.Equal("fast", Part(ui, "clock").Grade);
        Assert.Null(ui.State.Hand.Part);
    }

    [AvaloniaFact]
    public void A_board_goes_on_the_grid_and_a_DIP_and_a_module_into_holes()
    {
        var ui = Open();
        ui.Take("board");
        ui.Click(new PaintPoint(BoardX + 1430, BoardY + 670));
        ui.Settle();
        Assert.Equal(new WorkbenchPoint(BoardX, BoardY), Part(ui, "board").Position);

        // Held by the middle of its body, over the groove.
        ui.Take("chip");
        ui.Click(Hole("f3") + new PaintPoint(170, -130));
        ui.Take("module");
        ui.Click(Hole("h10") + new PaintPoint(110, -360));
        ui.Settle();

        Assert.Equal(["f3", "f4", "f5", "f6", "e6", "e5", "e4", "e3"], Holes(Part(ui, "chip")));
        Assert.Equal(["h10", "h11", "h12"], Holes(Part(ui, "module")));
    }

    [AvaloniaFact]
    public void A_part_with_two_leads_goes_in_with_two_clicks_or_one_drag()
    {
        var ui = OpenWithBoard();

        ui.Take("resistor");
        ui.Click(Hole("a1"));
        Assert.Empty(ui.Logic.Sent.OfType<PlacePart>().Skip(1));
        ui.Click(Hole("a5"));
        PlaceTwoLeads(ui, "led", "b5", "b7");

        Assert.Equal(["a1", "a5"], Holes(Part(ui, "resistor")));
        Assert.Equal(["b5", "b7"], Holes(Part(ui, "led")));
        Assert.Null(ui.State.Hand.Part);
    }

    [AvaloniaFact]
    public void Shift_keeps_another_copy_in_hand()
    {
        var ui = OpenWithBoard();
        ui.Take("led");

        ui.Drag(Hole("a1"), Hole("a3"), RawInputModifiers.Shift);
        Assert.Equal("led", ui.State.Hand.Part!.Id);
        ui.Click(Hole("a5"));
        ui.Click(Hole("a7"));
        ui.Settle();

        Assert.Equal(2, ui.Build.Parts.Count(part => part.PartId == "led"));
        Assert.Null(ui.State.Hand.Part);
    }

    [AvaloniaFact]
    public void Where_it_cannot_go_the_preview_is_blocked_the_part_stays_in_hand_and_the_reason_is_shown_briefly()
    {
        var ui = OpenWithBoard();
        PlaceTwoLeads(ui, "led", "a1", "a3");

        ui.Take("led");
        ui.Click(Hole("a1"));

        Assert.True(ui.Preview!.IsBlocked);
        Assert.Equal("led", ui.State.Hand.Part!.Id);
        Assert.Equal("The hole a1 is taken.", ui.Find<TextBlock>("RefusalText").Text);
        Assert.True(ui.Find<Border>("Refusal").IsVisible);
        ui.Wait(MainWindow.RefusalTime.TotalSeconds);
        Assert.False(ui.Find<Border>("Refusal").IsVisible);

        // Leads further apart than the part allows.
        ui.Click(Hole("b1"));
        ui.Click(Hole("b9"));
        ui.Settle();
        Assert.Equal("led", ui.State.Hand.Part!.Id);
        Assert.Contains("reach 4", ui.Find<TextBlock>("RefusalText").Text);
        Assert.Single(ui.Build.Parts, part => part.PartId == "led");
    }

    [AvaloniaFact]
    public void A_command_the_game_mode_refuses_shows_its_text()
    {
        // The list is hidden under a limit, so the refusal is on a removal and a wire laid by a drag.
        var ui = Open(new CountedMode(0));

        ui.Logic.Send(new PlacePart(1, new("board", "standard"), new(BoardX, BoardY), []));
        ui.Settle();

        Assert.Equal("No copy is left.", ui.Find<TextBlock>("RefusalText").Text);
        Assert.True(ui.Find<Border>("Refusal").IsVisible);
        Assert.Empty(ui.Build.Parts);
    }

    [AvaloniaFact]
    public void A_logic_that_fails_is_said_and_stays_on_screen()
    {
        var ui = Open(new FailingMode());

        ui.Take("module");
        ui.Click(new PaintPoint(1000, 2000));
        ui.Wait(10);

        Assert.True(ui.Find<Border>("Failure").IsVisible);
        Assert.Contains("lost count", ui.Find<TextBlock>("FailureText").Text);
    }

    [AvaloniaFact]
    public void A_drag_from_a_hole_or_a_free_pin_to_another_lays_a_wire()
    {
        var ui = OpenWithBoard();
        ui.Take("module");
        ui.Click(new PaintPoint(1000, 3000));
        ui.Settle();
        var module = Part(ui, "module");
        var pin = new PaintPoint(module.Position.X + 100, module.Position.Y);

        ui.DragTo(Hole("a1"), Hole("a8"));
        Assert.Equal((Hole("a1"), Hole("a8")), ui.Effects.WireInProgress);
        ui.Up(Hole("a8"));
        ui.Drag(pin, Hole("j2"));
        ui.Drag(Hole("a10"), new PaintPoint(4000, 3000));
        ui.Settle();

        Assert.Null(ui.Effects.WireInProgress);
        Assert.Collection(
            ui.Build.Wires,
            wire => Assert.Equal((PlugPoint.AtHole(1, "a1"), PlugPoint.AtHole(1, "a8")), (wire.From, wire.To)),
            wire => Assert.Equal((PlugPoint.AtPin(module.Id, 2), PlugPoint.AtHole(1, "j2")), (wire.From, wire.To)));
    }

    [AvaloniaFact]
    public void A_wire_in_hand_is_laid_with_two_clicks()
    {
        var ui = OpenWithBoard();

        ui.Take("wire");
        ui.Click(Hole("a1"));
        ui.Click(Hole("c9"));
        ui.Settle();

        Assert.Equal("wire", Assert.Single(ui.Build.Wires).PartId);
        Assert.Null(ui.State.Hand.Part);
    }

    [AvaloniaFact]
    public void A_click_selects_and_Delete_removes()
    {
        var ui = OpenWithBoard();
        PlaceTwoLeads(ui, "led", "a1", "a3");
        ui.Drag(Hole("h1"), Hole("h9"));
        ui.Settle();

        // Between two holes, on the wire's sag, then on the LED's body.
        ui.Click(Hole("h5") + new PaintPoint(50, 64));
        Assert.True(ui.State.Selection.Item!.IsWire);
        Assert.NotNull(ui.Effects.Selection);
        ui.Key(PhysicalKey.Delete);
        ui.Settle();
        Assert.Empty(ui.Build.Wires);
        Assert.Null(ui.Effects.Selection);

        ui.Click(Hole("a2") + new PaintPoint(0, -55));
        ui.Key(PhysicalKey.Delete);
        ui.Settle();
        Assert.Equal("board", Assert.Single(ui.Build.Parts).PartId);
    }

    [AvaloniaFact]
    public void A_right_click_alone_removes_nothing_and_with_Shift_it_removes()
    {
        var ui = OpenWithBoard();
        PlaceTwoLeads(ui, "led", "a1", "a3");
        var body = Hole("a2") + new PaintPoint(0, -55);

        ui.Click(body, MouseButton.Right);
        ui.Settle();
        Assert.Equal(2, ui.Build.Parts.Count);

        ui.Click(body, MouseButton.Right, RawInputModifiers.Shift);
        ui.Settle();
        Assert.Single(ui.Build.Parts);
    }

    [AvaloniaFact]
    public void A_part_dragged_by_its_body_is_previewed_and_moved_unless_it_cannot_go_there()
    {
        var ui = OpenWithBoard();
        PlaceTwoLeads(ui, "led", "a1", "a3");
        ui.Take("chip");
        ui.Click(Hole("f3") + new PaintPoint(150, -150));
        ui.Settle();
        var chip = Hole("f3") + new PaintPoint(150, -100);

        ui.DragTo(chip, chip + new PaintPoint(1000, 0));
        Assert.Equal(("chip", false), (ui.Preview!.Data.Id, ui.Preview.IsBlocked));
        ui.Up(chip + new PaintPoint(1000, 0));
        ui.Settle();
        Assert.Equal("f13", Holes(Part(ui, "chip")).First());

        // Two leads keep their span.
        ui.Drag(Hole("a2") + new PaintPoint(0, -55), Hole("b6") + new PaintPoint(0, -55));
        ui.Settle();
        Assert.Equal(["b5", "b7"], Holes(Part(ui, "led")));

        var sent = ui.Logic.Sent.Count;
        // Between four holes, out of the reach of each.
        var led = Hole("b5") + new PaintPoint(50, -52);
        ui.DragTo(led, new PaintPoint(4500, 3000));
        Assert.True(ui.Preview!.IsBlocked);
        ui.Up(new PaintPoint(4500, 3000));
        Assert.Equal(sent, ui.Logic.Sent.Count);
    }

    [AvaloniaFact]
    public void A_board_moved_is_previewed_with_what_it_carries_and_takes_its_wires()
    {
        var ui = OpenWithBoard();
        PlaceTwoLeads(ui, "led", "a1", "a3");
        ui.Drag(Hole("h1"), Hole("h9"));
        ui.Settle();
        // Its edge has no hole.
        var edge = new PaintPoint(BoardX - 100, BoardY + 700);

        ui.DragTo(edge, edge + new PaintPoint(500, 1000));
        Assert.Equal("led", Assert.Single(ui.Preview!.CarriedParts).Data.Id);
        ui.Up(edge + new PaintPoint(500, 1000));
        ui.Settle();

        Assert.Equal(new WorkbenchPoint(BoardX + 500, BoardY + 1000), Part(ui, "board").Position);
        Assert.Equal(new WorkbenchPoint(BoardX + 500, BoardY + 1300), Part(ui, "led").Position);
        Assert.Equal(Hole("h1") + new PaintPoint(500, 1000), ui.State.Layout.Wires[0].Curve.Start);
    }

    [AvaloniaFact]
    public void A_part_moved_off_the_workbench_is_not_previewed_and_stays_where_it_was()
    {
        var ui = OpenWithBoard();
        PlaceTwoLeads(ui, "led", "a1", "a3");
        var sent = ui.Logic.Sent.Count;
        var body = Hole("a2") + new PaintPoint(0, -55);

        ui.DragTo(ui.OnScreen(body), ui.Line("led"));
        Assert.Null(ui.Preview);
        ui.Up(ui.Line("led"));
        ui.Settle();

        Assert.Equal(sent, ui.Logic.Sent.Count);
        Assert.Equal(["a1", "a3"], Holes(Part(ui, "led")));
    }

    [AvaloniaFact]
    public void A_wire_let_go_off_the_workbench_is_not_previewed_nor_laid()
    {
        var ui = OpenWithBoard();
        // The first columns of the board go under the Parts list.
        ui.Drag(ui.OnScreen(Hole("a20")), ui.OnScreen(Hole("a20")) - new Vector(200, 0), MouseButton.Middle);
        var hidden = ui.OnScreen(Hole("a1"));
        Assert.True(hidden.X < 240);
        var sent = ui.Logic.Sent.Count;

        ui.DragTo(ui.OnScreen(Hole("a20")), hidden);
        Assert.Null(ui.Effects.WireInProgress);
        ui.Up(hidden);
        ui.Settle();

        Assert.Equal(sent, ui.Logic.Sent.Count);
    }

    [AvaloniaFact]
    public void A_right_click_anywhere_in_the_window_empties_the_hand()
    {
        var ui = Open();
        var title = ui.Find<TextBlock>("PartsTitle");
        var panel = ui.Find<Border>("PartsPanel");

        foreach (var at in new[]
        {
            title.TranslatePoint(new Point(3, 3), ui.Window)!.Value,
            panel.TranslatePoint(new Point(panel.Bounds.Width / 2, panel.Bounds.Height - 5), ui.Window)!.Value,
        })
        {
            ui.Take("led");
            ui.Click(at, MouseButton.Right);
            Assert.Null(ui.State.Hand.Part);
        }
    }

    [AvaloniaFact]
    public void A_mode_that_fails_ends_the_playthrough_which_takes_no_more_input()
    {
        var ui = new Ui(new Playthrough(TestParts.All, new FailingMode(), "gamer"), TestParts.Texts);

        ui.Take("module");
        ui.Click(new PaintPoint(1000, 2000), modifiers: RawInputModifiers.Shift);
        ui.Settle();

        Assert.Null(ui.State.Hand.Part);
        Assert.Null(ui.Preview);
        var said = ui.Find<TextBlock>("FailureText").Text!;
        Assert.Contains("gamer", said);
        Assert.Contains("lost count", said);
        var sent = ui.Logic.Sent.Count;
        var at = ui.OnScreen(new(1000, 1000));

        ui.Take("board");
        Assert.Null(ui.State.Hand.Part);
        ui.Drag(ui.Line("board"), at);
        ui.Drag(at, at + new Vector(50, 50), MouseButton.Middle);
        ui.Input(window => window.MouseWheel(at, new Vector(0, 1)));
        ui.Key(PhysicalKey.Delete);
        ui.Wait(10);

        Assert.Equal(sent, ui.Logic.Sent.Count);
        Assert.Equal(at, ui.OnScreen(new(1000, 1000)));
        Assert.Null(ui.Preview);
        Assert.True(ui.Find<Border>("Failure").IsVisible);
    }

    [AvaloniaFact]
    public void A_lost_capture_ends_the_gesture()
    {
        var ui = OpenWithBoard();
        IPointer? pointer = null;
        ui.Window.AddHandler(InputElement.PointerPressedEvent, (_, e) => pointer = e.Pointer, handledEventsToo: true);

        ui.DragTo(Hole("a1"), Hole("a8"));
        Assert.NotNull(ui.Effects.WireInProgress);
        ui.Input(_ => pointer!.Capture(null));

        Assert.Null(ui.Effects.WireInProgress);
        var sent = ui.Logic.Sent.Count;
        ui.Up(Hole("a8"));
        Assert.Equal(sent, ui.Logic.Sent.Count);
    }

    [AvaloniaFact]
    public void Space_and_a_drag_pan_after_a_click_in_the_Parts_list()
    {
        var ui = OpenWithBoard();
        ui.Take("led");
        ui.Take("led");
        var start = ui.OnScreen(Hole("a1"));
        var by = new Vector(40, 25);

        ui.Input(window => window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None));
        ui.Drag(start, start + by);
        ui.Input(window => window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None));

        Assert.Equal(start + by, ui.OnScreen(Hole("a1")));
        Assert.Empty(ui.Build.Wires);
    }

    [AvaloniaFact]
    public void The_wheel_zooms_around_the_pointer_within_its_limits()
    {
        var ui = OpenWithBoard();
        var at = ui.OnScreen(Hole("e10"));

        ui.Input(window => window.MouseWheel(at, new Vector(0, 1)));
        Assert.Equal(Camera.ZoomStep, ui.State.Camera.Zoom, 6);
        Assert.Equal(at.X, ui.OnScreen(Hole("e10")).X, 3);
        Assert.Equal(at.Y, ui.OnScreen(Hole("e10")).Y, 3);

        ui.Input(window => window.MouseWheel(at, new Vector(0, 20)));
        Assert.Equal(Camera.MaximumZoom, ui.State.Camera.Zoom);
        ui.Input(window => window.MouseWheel(at, new Vector(0, -40)));
        Assert.Equal(Camera.MinimumZoom, ui.State.Camera.Zoom);
    }

    [AvaloniaFact]
    public void The_middle_button_and_space_with_a_drag_pan_the_view()
    {
        var ui = OpenWithBoard();
        var start = ui.OnScreen(Hole("a1"));
        var by = new Vector(40, 25);

        ui.Drag(start, start + by, MouseButton.Middle);
        Assert.Equal(start + by, ui.OnScreen(Hole("a1")));

        ui.Input(window => window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None));
        ui.Drag(start + by, start + by * 2);
        ui.Input(window => window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None));

        Assert.Equal(start + by * 2, ui.OnScreen(Hole("a1")));
        Assert.Empty(ui.Build.Wires);
    }

    [AvaloniaFact]
    public void The_pin_under_the_pointer_is_named()
    {
        var ui = OpenWithBoard();
        ui.Take("chip");
        ui.Click(Hole("f3") + new PaintPoint(150, -150));
        ui.Settle();

        ui.Move(Hole("f4"));
        Assert.Equal("2 · DI", ui.Effects.HoveredPin!.Text);
        ui.Move(Hole("a10"));
        Assert.Null(ui.Effects.HoveredPin);
        Assert.Equal(Hole("a10"), ui.Effects.Hovered);
    }

    [AvaloniaFact]
    public void Escape_and_a_right_click_give_up_the_gesture_or_empty_the_hand()
    {
        var ui = OpenWithBoard();
        PlaceTwoLeads(ui, "led", "a1", "a3");
        var sent = ui.Logic.Sent.Count;

        ui.Take("led");
        ui.Key(PhysicalKey.Escape);
        Assert.Null(ui.State.Hand.Part);

        ui.Take("resistor");
        ui.Click(Hole("c1"));
        ui.Click(Hole("c3"), MouseButton.Right);
        Assert.Null(ui.State.Hand.Part);
        Assert.Null(ui.State.Hand.FirstEnd);

        ui.DragTo(Hole("d1"), Hole("d8"));
        ui.Key(PhysicalKey.Escape);
        Assert.Null(ui.Effects.WireInProgress);
        ui.Up(Hole("d8"));

        var body = Hole("a2") + new PaintPoint(0, -55);
        ui.DragTo(body, body + new PaintPoint(500, 0));
        ui.Down(ui.OnScreen(body + new PaintPoint(500, 0)), MouseButton.Right, RawInputModifiers.LeftMouseButton);
        Assert.Null(ui.Preview);
        ui.Up(body + new PaintPoint(500, 0));
        ui.Settle();

        ui.DragTo(ui.Line("led"), ui.OnScreen(Hole("e5")));
        ui.Key(PhysicalKey.Escape);
        ui.Up(Hole("e5"));
        ui.Settle();

        Assert.Null(ui.State.Hand.Part);
        Assert.Equal(sent, ui.Logic.Sent.Count);
    }

    [AvaloniaFact]
    public void A_drawing_that_throws_leaves_its_package_drawn_and_is_logged()
    {
        var ui = OpenWithBoard();

        PlaceTwoLeads(ui, "broken", "a1", "a3");
        ui.Window.CaptureRenderedFrame();
        ui.Settle();

        Assert.Contains(ui.Log, line => line.Contains("broken") && line.Contains("no ink"));
        Assert.Equal(2, ui.Build.Parts.Count);
    }
}
