using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Electronic.App.Workbenches;
using Electronic.Contract;
using Electronic.Contract.Electrical;
using Electronic.Host;
using Electronic.Host.Builds;
using Electronic.Host.Logic;

namespace Electronic.App.Tests;

/// <summary>
/// The Net trace: Alt held with the pointer on a wire, a hole or a pin highlights the whole Net and names its pins.
/// </summary>
/// <remarks>Brought over from NetTraceViewTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class NetTraceViewTests
{
    private const int BoardX = 500;
    private const int BoardY = 500;

    // A push button: the legs of each side are one piece of metal, and pressing it joins the two sides.
    private static readonly PartData Button = new(
        "button", new ModulePackage(4), ["1", "2", "3", "4"], [new("standard", 0m)],
        electrical: new()
        {
            Pins = [.. Enumerable.Range(1, 4).Select(n => new PinData(n, PinKind.Passive))],
            Contacts = [new(2, 3, 0)],
            ControlCount = 1,
        },
        controls: [new("press", ControlKind.PushButton, new(0, -600, 120, 120))],
        joined: [new(1, 2), new(3, 4)]);

    private static readonly IReadOnlyDictionary<string, string> Texts =
        new Dictionary<string, string>(TestParts.Texts) { ["part.button"] = "Button" };

    /// <summary>A window with the board down.</summary>
    private static Ui Open()
    {
        var ui = new Ui(new Playthrough([.. TestParts.All, Button], new DefaultMode()), Texts);
        ui.Take("board");
        ui.Click(new PaintPoint(BoardX + 1450, BoardY + 700));
        ui.Settle();
        return ui;
    }

    private static PaintPoint Hole(string name)
    {
        var hole = TestParts.Board.FindHole(name)!;
        return new(BoardX + hole.X, BoardY + hole.Y);
    }

    private static NetTrace Trace(Ui ui) => ui.Effects.Trace;

    private static void AltOn(Ui ui, PaintPoint point) => ui.Move(ui.OnScreen(point), RawInputModifiers.Alt);

    private static void PressAlt(Ui ui) =>
        ui.Input(window => window.KeyPressQwerty(PhysicalKey.AltLeft, RawInputModifiers.Alt));

    private static void ReleaseAlt(Ui ui) =>
        ui.Input(window => window.KeyReleaseQwerty(PhysicalKey.AltLeft, RawInputModifiers.None));

    /// <summary>What the system does when another window takes the focus, which the headless platform never does.</summary>
    private static void Deactivate(Window window)
    {
        var platform = typeof(TopLevel).GetProperty("PlatformImpl")!.GetValue(window)!;
        ((Action)platform.GetType().GetProperty("Deactivated")!.GetValue(platform)!)();
    }

    private static void Wire(Ui ui, string from, string to)
    {
        ui.Drag(Hole(from), Hole(to));
        ui.Settle();
    }

    /// <summary>A chip on columns 3 to 6 and a wire from the strip of its pin 1 to column 20.</summary>
    private static Ui ChipAndWire()
    {
        var ui = Open();
        PlaceChip(ui, "f3");
        Wire(ui, "j3", "a20");
        return ui;
    }

    private static void PlaceChip(Ui ui, string pin1)
    {
        ui.Take("chip");
        ui.Click(Hole(pin1) + new PaintPoint(170, -130));
        ui.Settle();
    }

    private static void PlaceTwoLeads(Ui ui, string partId, string from, string to)
    {
        ui.Take(partId);
        ui.Drag(Hole(from), Hole(to));
        ui.Settle();
    }

    private static IEnumerable<string> HoleNames(Ui ui) =>
        Trace(ui).Holes.Select(at => TestParts.Board.Holes.Single(hole => Hole(hole.Name) == at).Name).Order();

    private static IEnumerable<string> Names(Ui ui) => Trace(ui).Pins.Select(pin => pin.Name).Order();

    private static IEnumerable<PaintPoint> Sorted(IEnumerable<PaintPoint> points) =>
        points.OrderBy(point => point.X).ThenBy(point => point.Y);

    private static IReadOnlyList<PaintPoint> WirePath(Ui ui) =>
        WorkbenchLayout.Of(ui.Build, ui.State.Parts).Wires.Single().Curve.Samples;

    private static string[] Column(string rows, int column) => [.. rows.Select(row => $"{row}{column}")];

    [AvaloniaFact]
    public void Alt_on_a_wire_highlights_the_whole_net_with_its_wires_holes_and_pin_names()
    {
        var ui = ChipAndWire();
        var path = WirePath(ui);

        AltOn(ui, path[path.Count / 2]);

        Assert.Equal(path, Assert.Single(Trace(ui).Wires));
        Assert.Equal([.. Column("abcde", 20), .. Column("fghij", 3)], HoleNames(ui));
        Assert.Equal(["CS"], Names(ui));
    }

    [AvaloniaFact]
    public void Alt_on_either_end_of_the_net_shows_the_same_net()
    {
        var ui = ChipAndWire();
        AltOn(ui, Hole("h3"));
        var first = Trace(ui);

        AltOn(ui, Hole("c20"));

        Assert.Single(first.Wires);
        Assert.Equal(10, first.Holes.Count);
        Assert.Equal(Sorted(first.Holes), Sorted(Trace(ui).Holes));
        Assert.Equal(first.Pins, Trace(ui).Pins);
    }

    [AvaloniaFact]
    public void Alt_on_a_pin_not_planted_shows_its_net_and_names_every_pin_on_it()
    {
        var ui = Open();
        PlaceChip(ui, "f3");
        ui.Take("module");
        ui.Click(new PaintPoint(1000, 3000));
        ui.Settle();
        var module = WorkbenchLayout.Of(ui.Build, ui.State.Parts).Parts.Single(part => part.Data.Id == "module");
        ui.Drag(Hole("c3"), module.Pins[1]);
        ui.Settle();
        Assert.Single(ui.Build.Wires);

        AltOn(ui, module.Pins[1]);

        Assert.Equal(["OUT", "VCC"], Names(ui));
        Assert.Contains(module.Pins[1], Trace(ui).Pins.Select(pin => pin.At));
        Assert.Single(Trace(ui).Wires);
    }

    [AvaloniaFact]
    public void Alt_on_a_part_body_or_on_a_net_with_no_pin_shows_nothing()
    {
        var ui = ChipAndWire();

        // Between the two rows of the chip's legs, away from any hole.
        AltOn(ui, Hole("f4") + new PaintPoint(50, -150));
        Assert.True(Trace(ui).IsEmpty);

        AltOn(ui, Hole("h15"));
        Assert.True(Trace(ui).IsEmpty);
    }

    [AvaloniaFact]
    public void A_resistor_does_not_carry_the_trace_from_one_net_to_the_other()
    {
        var ui = Open();
        PlaceTwoLeads(ui, "resistor", "c20", "c24");

        AltOn(ui, Hole("a20"));

        // The resistor's pins are known by number alone: marked, but not named.
        Assert.Equal([""], Names(ui));
        Assert.Equal(Column("abcde", 20), HoleNames(ui));
    }

    [AvaloniaFact]
    public void A_push_button_joins_its_two_sides_only_while_pressed()
    {
        var ui = Open();
        ui.Take("button");
        ui.Click(Hole("h8") + new PaintPoint(160, -360));
        ui.Settle();
        var button = WorkbenchLayout.Of(ui.Build, ui.State.Parts).Parts.Single(part => part.Data.Id == "button");
        var actuator = button.Origin + new PaintPoint(60, -540);

        AltOn(ui, Hole("j8"));
        Assert.Equal(["", ""], Names(ui));

        ui.Down(ui.OnScreen(actuator), MouseButton.Left, RawInputModifiers.Alt);
        ui.Settle();
        // The pointer stays on the button, whose pins are shown where it rests.
        ui.Move(ui.OnScreen(Hole("j8")), RawInputModifiers.Alt | RawInputModifiers.LeftMouseButton);
        Assert.Equal(["", "", "", ""], Names(ui));

        ui.Up(ui.OnScreen(Hole("j8")), MouseButton.Left, RawInputModifiers.Alt);
        ui.Settle();
        Assert.Equal(["", ""], Names(ui));
    }

    [AvaloniaFact]
    public void The_trace_is_the_same_switched_off_and_switched_on()
    {
        var ui = ChipAndWire();
        AltOn(ui, Hole("h3"));
        var off = Trace(ui);

        ui.State.Send(number => new SwitchPower(number, true));
        ui.Settle();
        Assert.NotNull(ui.Logic.Seen!.Run);
        AltOn(ui, Hole("i3"));

        Assert.False(off.IsEmpty);
        Assert.Equal(off.Holes, Trace(ui).Holes);
        Assert.Equal(off.Pins, Trace(ui).Pins);
        Assert.Equal(off.Wires.Single(), Trace(ui).Wires.Single());
    }

    [AvaloniaFact]
    public void Pressing_and_releasing_Alt_with_a_still_pointer_starts_and_ends_the_trace()
    {
        var ui = ChipAndWire();
        ui.Move(Hole("h3"));

        PressAlt(ui);
        Assert.False(Trace(ui).IsEmpty);

        ReleaseAlt(ui);
        Assert.True(Trace(ui).IsEmpty);
    }

    [AvaloniaFact]
    public void Letting_go_of_Alt_is_seen_from_the_pointer_and_leaving_the_workbench_ends_the_trace()
    {
        var ui = ChipAndWire();
        AltOn(ui, Hole("h3"));
        ui.Move(Hole("h3"));
        Assert.True(Trace(ui).IsEmpty);

        AltOn(ui, Hole("h3"));
        ui.Move(ui.Line("led"), RawInputModifiers.Alt);
        Assert.True(Trace(ui).IsEmpty);
    }

    [AvaloniaFact]
    public void Alt_is_kept_from_any_menu_and_the_focus_stays_where_it_was()
    {
        var ui = ChipAndWire();
        AltOn(ui, Hole("h3"));
        var focused = ui.Window.FocusManager!.GetFocusedElement();
        var handled = new List<bool>();
        ui.Window.AddHandler(InputElement.KeyDownEvent, (_, e) => handled.Add(e.Handled), handledEventsToo: true);
        ui.Window.AddHandler(InputElement.KeyUpEvent, (_, e) => handled.Add(e.Handled), handledEventsToo: true);

        PressAlt(ui);
        ReleaseAlt(ui);

        // Handled, or Windows would give the next keys to the window's system menu.
        Assert.Equal([true, true], handled);
        Assert.Same(focused, ui.Window.FocusManager.GetFocusedElement());
    }

    [AvaloniaFact]
    public void Losing_the_focus_of_the_window_ends_the_trace_until_Alt_is_seen_again()
    {
        var ui = ChipAndWire();
        AltOn(ui, Hole("h3"));

        ui.Input(Deactivate);
        Assert.True(Trace(ui).IsEmpty);

        AltOn(ui, Hole("h3"));
        Assert.False(Trace(ui).IsEmpty);
    }

    [AvaloniaFact]
    public void The_trace_follows_the_pointer_from_one_net_to_another()
    {
        var ui = ChipAndWire();
        PlaceChip(ui, "f12");
        AltOn(ui, Hole("h3"));
        Assert.Equal(10, Trace(ui).Holes.Count);

        AltOn(ui, Hole("h12"));

        Assert.Equal(Column("fghij", 12), HoleNames(ui));
        Assert.Empty(Trace(ui).Wires);
    }

    [AvaloniaFact]
    public void A_part_in_hand_shows_no_trace()
    {
        var ui = ChipAndWire();
        ui.Take("led");

        AltOn(ui, Hole("h3"));
        Assert.True(Trace(ui).IsEmpty);

        ui.Key(PhysicalKey.Escape);
        AltOn(ui, Hole("h3"));
        Assert.False(Trace(ui).IsEmpty);
    }

    [AvaloniaFact]
    public void Pulling_a_wire_shows_no_trace_and_it_comes_back_at_the_end_while_Alt_is_held()
    {
        var ui = ChipAndWire();

        ui.DragTo(ui.OnScreen(Hole("h3")), ui.OnScreen(Hole("h10")), MouseButton.Left, RawInputModifiers.Alt);
        Assert.True(Trace(ui).IsEmpty);

        ui.Up(ui.OnScreen(Hole("h10")), MouseButton.Left, RawInputModifiers.Alt);
        ui.Settle();

        Assert.Equal(2, Trace(ui).Wires.Count);
    }

    [AvaloniaFact]
    public void Moving_a_part_shows_no_trace()
    {
        var ui = ChipAndWire();
        var grab = Hole("f4") + new PaintPoint(50, -150);

        ui.DragTo(ui.OnScreen(grab), ui.OnScreen(Hole("h3")), MouseButton.Left, RawInputModifiers.Alt);

        Assert.True(Trace(ui).IsEmpty);
    }

    [AvaloniaFact]
    public void The_trace_is_recomputed_when_the_build_changes_under_a_still_pointer()
    {
        var ui = ChipAndWire();
        AltOn(ui, Hole("h3"));
        Assert.Equal(10, Trace(ui).Holes.Count);

        ui.State.Send(number => new AddWire(
            number, new("wire", "standard"), PlugPoint.AtHole(1, "g3"), PlugPoint.AtHole(1, "a25")));
        ui.Settle();

        Assert.Equal(15, Trace(ui).Holes.Count);
        Assert.Equal(2, Trace(ui).Wires.Count);

        ui.State.Send(number => new RemoveItem(number, ui.Build.Wires[^1].Id));
        ui.Settle();
        Assert.Equal(10, Trace(ui).Holes.Count);
    }

    [AvaloniaFact]
    public void The_trace_sends_no_command_and_leaves_the_selection()
    {
        var ui = ChipAndWire();
        var sent = ui.Logic.Sent.Count;

        AltOn(ui, Hole("h3"));
        PressAlt(ui);
        ReleaseAlt(ui);

        Assert.Equal(sent, ui.Logic.Sent.Count);
        Assert.Null(ui.State.Selection.Item);
    }

    [AvaloniaFact]
    public void The_trace_stays_on_the_right_points_on_a_zoomed_and_moved_workbench()
    {
        var ui = ChipAndWire();
        ui.Input(window => window.MouseWheel(ui.OnScreen(Hole("a1")), new(0, 2)));
        ui.Drag(ui.OnScreen(Hole("h10")), ui.OnScreen(Hole("h10")) + new Point(60, 40), MouseButton.Middle);

        AltOn(ui, Hole("h3"));

        Assert.Equal(10, Trace(ui).Holes.Count);
        Assert.Equal(["CS"], Names(ui));
    }
}
