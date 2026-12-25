using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Logic;
using static Electronic.Host.Tests.TestParts;

namespace Electronic.Host.Tests;

/// <summary>Commands that edit the build: the logic thread alone decides, and a refusal changes nothing.</summary>
/// <remarks>Brought over from BuildCommandTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class BuildCommandTests
{
    [Fact]
    public void Placing_a_part_shows_it_in_the_build_and_says_its_id()
    {
        var driver = new LogicDriver();
        var before = driver.Slice().Build;

        var number = driver.Send(n => Place(n, "board", new(1000, 2000)));
        var after = driver.Slice().Build;

        Assert.Equal(new CommandDone(number, 1), Assert.Single(driver.Events()));
        var part = Assert.Single(after.Parts);
        Assert.Equal((1, "board", "standard", new WorkbenchPoint(1000, 2000)), (part.Id, part.PartId, part.Grade, part.Position));
        Assert.True(after.Version > before.Version);
        Assert.Empty(before.Parts);
    }

    [Fact]
    public void A_wire_is_drawn_and_removed_and_its_id_is_not_given_again()
    {
        var driver = new LogicDriver();
        driver.Send(n => Place(n, "board"));
        driver.Send(n => Wire(n, Hole(1, "a1"), Hole(1, "a2")));
        Assert.Equal(new PlacedWire(2, "wire", "standard", Hole(1, "a1"), Hole(1, "a2")), Assert.Single(driver.Slice().Build.Wires));

        var number = driver.Send(n => new RemoveItem(n, 2));
        driver.Send(n => Wire(n, Hole(1, "a1"), Hole(1, "a2")));

        Assert.Equal(3, Assert.Single(driver.Slice().Build.Wires).Id);
        Assert.Contains(new CommandDone(number, null), driver.Events());
    }

    [Fact]
    public void A_snapshot_shares_the_build_until_it_changes()
    {
        var driver = new LogicDriver();
        driver.PlaceCircuit();
        var first = driver.Slice().Build;

        driver.Send(n => Place(n, "nothing"));

        Assert.Same(first, driver.Slice().Build);
    }

    public static TheoryData<string, Func<long, Command>, string> RefusedCommands => new()
    {
        { "unknown part", n => Place(n, "nothing"), "unknown-part" },
        { "unknown grade", n => new PlacePart(n, new("led", "gold"), new(0, 0), []), "unknown-grade" },
        { "wire placed", n => Place(n, "wire"), "not-placed" },
        { "part drawn as a wire", n => new AddWire(n, Copy("led"), Hole(1, "c1"), Hole(1, "c2")), "not-a-wire" },
        { "board with a pin", n => Place(n, "board", null, new PlantedPin(1, 1, "c1")), "wrong-pins" },
        { "one lead only", n => Place(n, "led", null, new PlantedPin(1, 1, "c1")), "wrong-pins" },
        { "lead given twice", n => Place(n, "led", null, new(1, 1, "c1"), new(1, 1, "c2")), "wrong-pins" },
        { "unknown pin", n => Place(n, "led", null, new(1, 1, "c1"), new(3, 1, "c2")), "wrong-pins" },
        { "DIP short of a pin", n => Place(n, "chip", new(0, 400), ChipPins(1, 6)[..3]), "wrong-pins" },
        { "DIP off its holes", n => Place(n, "chip", new(0, 400), ChipPins(1, 6)), "wrong-pins" },
        { "occupied by a pin", n => Place(n, "led", null, new(1, 1, "a1"), new(2, 1, "c1")), "hole-occupied" },
        { "occupied by a wire", n => Place(n, "led", null, new(1, 1, "a2"), new(2, 1, "c1")), "hole-occupied" },
        { "both leads in one hole", n => Place(n, "led", null, new(1, 1, "c1"), new(2, 1, "c1")), "hole-occupied" },
        { "unknown hole", n => Place(n, "led", null, new(1, 1, "z9"), new(2, 1, "c1")), "no-such-hole" },
        { "unknown holder", n => Place(n, "led", null, new(1, 99, "a1"), new(2, 1, "c1")), "no-such-item" },
        { "leads too far", n => Place(n, "resistor", null, new(1, 1, "c1"), new(2, 1, "c5")), "leads-too-far" },
        { "wire into an occupied hole", n => Wire(n, Hole(1, "a1"), Hole(1, "c1")), "hole-occupied" },
        { "wire into an unknown hole", n => Wire(n, Hole(1, "z9"), Hole(1, "c1")), "no-such-hole" },
        { "wire onto a missing pin", n => Wire(n, PlugPoint.AtPin(2, 3), Hole(1, "c1")), "no-such-pin" },
        { "wire onto a missing part", n => Wire(n, PlugPoint.AtPin(99, 1), Hole(1, "c1")), "no-such-item" },
        { "wire with both ends together", n => Wire(n, Hole(1, "c1"), new(1, "c1", 2)), "wire-ends-together" },
        { "removing what is not there", n => new RemoveItem(n, 99), "no-such-item" },
        { "removing a board that holds parts", n => new RemoveItem(n, 1), "part-not-free" },
        { "moving a wire", n => new MovePart(n, 4, new(0, 0), []), "no-such-item" },
        { "moving into a taken hole", n => new MovePart(n, 3, new(0, 0), [new(1, 1, "a2"), new(2, 1, "c1")]), "hole-occupied" },
        { "moving into itself", n => new MovePart(n, 1, new(0, 0), [new(1, 1, "c1")]), "wrong-pins" },
    };

    [Theory]
    [MemberData(nameof(RefusedCommands))]
    public void A_refused_command_changes_nothing_and_never_reaches_the_mode(string why, Func<long, Command> command, string key)
    {
        var mode = new CountingMode(10);
        var driver = new LogicDriver(mode);
        driver.PlaceCircuit();
        var before = driver.Slice().Build;
        driver.Events();
        mode.Calls.Clear();

        var number = driver.Send(command);
        var after = driver.Slice().Build;

        var refused = Assert.IsType<CommandRefused>(Assert.Single(driver.Events()));
        Assert.Equal(number, refused.Number);
        Assert.True(refused.Reason.Key == "build.refused." + key, $"{why}: {refused.Reason.Key}");
        Assert.Same(before, after);
        Assert.Empty(mode.Calls);
    }

    [Fact]
    public void A_refusal_names_what_it_is_about()
    {
        var driver = new LogicDriver();
        driver.Send(n => Place(n, "board"));
        driver.Send(n => Place(n, "resistor", null, new(1, 1, "a1"), new(2, 1, "a5")));

        driver.Slice();

        var reason = Assert.IsType<CommandRefused>(driver.Events()[1]).Reason;

        Assert.Equal(
            new Message("build.refused.leads-too-far", MessageArgument.Key("part", "part.resistor"), MessageArgument.Number("span", 3)),
            reason);
    }

    [Fact]
    public void A_DIP_and_a_module_go_where_their_package_puts_their_pins_or_lie_loose()
    {
        var driver = new LogicDriver();
        driver.Send(n => Place(n, "board"));
        driver.Send(n => Place(n, "chip", new(0, 400), ChipPins(1, 1)));
        driver.Send(n => Place(n, "strip", new(500, 0), new(2, 1, "a7"), new(1, 1, "a6")));
        driver.Send(n => Place(n, "strip", new(2000, 0)));

        Assert.Equal([1, 2, 3, 4], driver.Slice().Build.Parts.Select(part => part.Id));
    }

    [Fact]
    public void No_two_pins_of_a_module_go_on_one_piece_of_metal()
    {
        var driver = new LogicDriver();
        driver.Send(n => Place(n, "rail"));
        driver.Send(n => Place(n, "strip", new(0, 0), new(1, 1, "p1"), new(2, 1, "p2")));
        var build = driver.Slice().Build;

        Assert.Single(build.Parts);
        Assert.Equal("build.refused.same-metal", Assert.IsType<CommandRefused>(driver.Events()[1]).Reason.Key);
    }

    [Fact]
    public void A_wire_plugged_onto_a_part_keeps_it_from_being_removed()
    {
        var driver = new LogicDriver();
        driver.Send(n => Place(n, "strip"));
        driver.Send(n => Place(n, "strip", new(500, 0)));
        driver.Send(n => Wire(n, PlugPoint.AtPin(2, 1), PlugPoint.AtPin(1, 1)));
        driver.Send(n => new RemoveItem(n, 2));

        Assert.Equal([1, 2], driver.Slice().Build.Parts.Select(part => part.Id));
        var refused = Assert.IsType<CommandRefused>(driver.Events()[^1]);
        Assert.Equal("build.refused.part-not-free", refused.Reason.Key);
    }

    [Fact]
    public void A_part_is_removed_once_nothing_hangs_on_it()
    {
        var driver = new LogicDriver();
        driver.PlaceCircuit();
        foreach (var id in new[] { 4, 3, 2, 1 })
            driver.Send(n => new RemoveItem(n, id));

        var build = driver.Slice().Build;

        Assert.Empty(build.Parts);
        Assert.Empty(build.Wires);
        Assert.All(driver.Events(), logicEvent => Assert.IsType<CommandDone>(logicEvent));
    }

    [Fact]
    public void A_board_moved_carries_the_parts_planted_in_it_and_its_wires_follow()
    {
        var driver = new LogicDriver();
        driver.PlaceCircuit();
        var before = driver.Slice().Build;

        driver.Send(n => new MovePart(n, 1, new(500, 700), []));
        var after = driver.Slice().Build;

        Assert.Equal(Enumerable.Repeat(new WorkbenchPoint(500, 700), 3), after.Parts.Select(part => part.Position));
        Assert.Equal(before.Parts[1].Pins, after.Parts[1].Pins);
        Assert.Equal(before.Wires, after.Wires);
    }

    [Fact]
    public void Two_leads_held_by_two_boards_stretch_and_a_reach_too_short_refuses_the_move()
    {
        var driver = new LogicDriver();
        driver.Send(n => Place(n, "board"));
        driver.Send(n => Place(n, "board", new(1000, 0)));
        driver.Send(n => Place(n, "resistor", new(900, 0), new(1, 1, "a10"), new(2, 2, "a1")));
        driver.Send(n => new MovePart(n, 2, new(1100, 0), []));
        Assert.Equal(new WorkbenchPoint(900, 0), driver.Slice().Build.Parts[2].Position);
        driver.Send(n => new MovePart(n, 1, new(100, 0), []));
        Assert.Equal(new WorkbenchPoint(1000, 0), driver.Slice().Build.Parts[2].Position);
        driver.Events();

        driver.Send(n => new MovePart(n, 2, new(1500, 0), []));

        Assert.Equal(new WorkbenchPoint(1100, 0), driver.Slice().Build.Parts[1].Position);
        Assert.Equal("build.refused.leads-too-far", Assert.IsType<CommandRefused>(Assert.Single(driver.Events())).Reason.Key);
    }

    [Fact]
    public void A_DIP_across_two_boards_keeps_them_from_moving()
    {
        var driver = new LogicDriver();
        driver.Send(n => Place(n, "board"));
        driver.Send(n => Place(n, "board", new(1000, 0)));
        driver.Send(n => Place(n, "chip", new(900, 400), new(1, 1, "c10"), new(2, 2, "c1"), new(3, 2, "b1"), new(4, 1, "b10")));
        driver.Send(n => new MovePart(n, 2, new(1500, 0), []));
        driver.Slice();

        var refused = Assert.IsType<CommandRefused>(driver.Events()[^1]);
        Assert.Equal("build.refused.part-straddles", refused.Reason.Key);
    }

    [Fact]
    public void A_part_moves_over_its_own_holes_and_a_move_to_where_it_is_changes_nothing()
    {
        var driver = new LogicDriver();
        driver.PlaceCircuit();
        driver.Send(n => new MovePart(n, 3, new(0, 0), [new(1, 1, "b4"), new(2, 1, "b5")]));
        var moved = driver.Slice().Build;
        Assert.Equal("b4", moved.Parts[2].Pins[0].Hole);
        driver.Events();

        var number = driver.Send(n => new MovePart(n, 3, new(0, 0), [new(2, 1, "b5"), new(1, 1, "b4")]));

        Assert.Same(moved, driver.Slice().Build);
        Assert.Equal(new CommandDone(number, null), Assert.Single(driver.Events()));
    }
}
