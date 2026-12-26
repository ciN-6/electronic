using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Logic;
using Electronic.Host.Saves;

namespace Electronic.Host.Tests;

/// <summary>A part placed that the mods no longer know as it was placed (CONTEXT.md, Ghost part).</summary>
public sealed class GhostTests : IDisposable
{
    private readonly PlaythroughFolder _folder = new();

    public GhostTests() => _folder.Base();

    public void Dispose() => _folder.Dispose();

    private void Cheap() => Price("cheap");

    private void Price(string mod)
    {
        _folder.Mods.Mod(mod, TestMods.Deps("base"));
        _folder.Part("resistor", """{ "price": 0.5 }""", mod);
    }

    /// <summary>A board (1), a resistor on it (2), a cell (3) and a wire between two holes (4).</summary>
    private string Saved(params string[] mods)
    {
        var id = _folder.Create(mods);
        var played = _folder.Open(id);
        played.Place("board");
        played.Place("resistor", new(1, 1, "a1"), new(2, 1, "a3"));
        played.Place("cell");
        played.Do(n => TestParts.Wire(n, TestParts.Hole(1, "b1"), TestParts.Hole(1, "b3")));
        played.Leave();
        _folder.NewProcess();
        return id;
    }

    private static bool[] Ghosts(BuildState build) =>
        [.. build.Parts.Select(part => part.Ghost is not null), .. build.Wires.Select(wire => wire.Ghost is not null)];

    [Fact]
    public void A_mod_that_changed_only_the_price_leaves_ghosts_and_brings_the_part_back()
    {
        Cheap();
        var id = Saved("base", "cheap");
        var folder = _folder.Mods.Folder("cheap");
        Directory.Move(folder, folder + ".away");
        // Core still has the same resistor: what stands on the workbench is not swapped for it.
        var written = _folder.Read(id);

        for (var opening = 0; opening < 2; opening++)
        {
            var played = _folder.Open(id, "cheap");
            Assert.Equal(["cheap"], played.Opened.GhostMods.Select(mod => mod.Id));
            Assert.Equal([false, true, false, false], Ghosts(played.Build));
            var ghost = played.Build.Parts[1];
            Assert.Equal((ghost.Position, 2), (written.Workbenches[0].Parts[1].Position, ghost.Pins.Count));
            Assert.Equal(new TwoLeadPackage(5), ghost.Ghost!.Data.Package);
            played.Leave();
            _folder.NewProcess();
        }

        var saved = _folder.Read(id);
        Assert.Equal(SaveCodec.Write(written with { SavedAt = saved.SavedAt, Mods = saved.Mods }), SaveCodec.Write(saved));
        Assert.Equal([("base", ModUse.Loaded), ("cheap", ModUse.Missing)], saved.Mods.Select(mod => (mod.Id, mod.Use)));
        Assert.Equal("Name of cheap", saved.Mods[1].Name);

        Directory.Move(folder + ".away", folder);
        _folder.NewProcess();
        using var back = _folder.Open(id);
        Assert.Equal([false, false, false, false], Ghosts(back.Build));
        Assert.Empty(back.Opened.GhostMods);
    }

    [Fact]
    public void A_mod_that_comes_to_change_a_part_without_its_shape_makes_no_ghost_and_is_noted()
    {
        var id = Saved("base");
        Cheap();
        _folder.Rewrite(id, save => save with { Mods = [.. save.Mods, new("cheap", "Cheap", "1.0.0", ModUse.Loaded)] });

        var played = _folder.Open(id);
        Assert.Equal([false, false, false, false], Ghosts(played.Build));
        played.Leave();

        Assert.Equal(["base", "cheap"], _folder.Read(id).Models.Single(model => model.Part == "resistor").Mods);
    }

    [Fact]
    public void A_part_no_mod_gives_any_more_is_a_ghost()
    {
        var id = Saved("base");
        File.Delete(Path.Combine(_folder.Mods.Folder("base"), "parts", "cell.json"));

        using var played = _folder.Open(id);

        Assert.Equal([false, false, true, false], Ghosts(played.Build));
    }

    [Fact]
    public void A_grade_no_longer_there_is_a_ghost()
    {
        var id = Saved("base");
        _folder.Part("cell", """
            { "package": { "kind": "module", "pins": 2 }, "price": 1, "pins": ["+", "-"], "grades": { "fine": {} } }
            """);

        using var played = _folder.Open(id);

        Assert.Equal([false, false, true, false], Ghosts(played.Build));
    }

    [Fact]
    public void A_part_of_another_shape_is_a_ghost()
    {
        var id = Saved("base");
        _folder.Part("resistor", PlaythroughFolder.Resistor(6));

        using var played = _folder.Open(id);

        Assert.Equal([false, true, false, false], Ghosts(played.Build));
        Assert.Equal(new TwoLeadPackage(5), played.Build.Parts[1].Ghost!.Data.Package);
    }

    [Fact]
    public void A_wire_no_mod_gives_any_more_is_a_ghost_and_stops_the_power()
    {
        var id = Saved("base");
        File.Delete(Path.Combine(_folder.Mods.Folder("base"), "parts", "wire.json"));

        using var played = _folder.Open(id);

        Assert.Equal([false, false, false, true], Ghosts(played.Build));
        Assert.Equal("build.refused.ghost-parts", played.Refusal(n => new SwitchPower(n, true)));
    }

    [Fact]
    public void A_ghost_board_keeps_the_live_parts_in_it_and_carries_them()
    {
        var id = Saved("base");
        File.Delete(Path.Combine(_folder.Mods.Folder("base"), "parts", "board.json"));
        using var played = _folder.Open(id);
        Assert.Equal([true, false, false, false], Ghosts(played.Build));

        played.Do(n => new MovePart(n, 1, new(500, 0), []));

        Assert.Equal(new WorkbenchPoint(500, 0), played.Build.Parts[1].Position);
        Assert.Equal("build.refused.part-not-free", played.Refusal(n => new RemoveItem(n, 1)));
    }

    [Fact]
    public void Power_is_refused_while_a_ghost_stays_and_accepted_once_it_is_removed()
    {
        var id = Saved("base");
        File.Delete(Path.Combine(_folder.Mods.Folder("base"), "parts", "cell.json"));
        using var played = _folder.Open(id);

        Assert.Equal("build.refused.ghost-parts", played.Refusal(n => new SwitchPower(n, true)));
        Assert.Null(played.Logic.Slice().Run);
        played.Do(n => new SwitchPower(n, false), n => new RemoveItem(n, 3), n => new SwitchPower(n, true));
        Assert.NotNull(played.Logic.Slice().Run);
    }

    [Fact]
    public void A_burnt_id_that_is_gone_makes_a_ghost_which_is_given_back_burnt_out()
    {
        var id = _folder.Create("base");
        var made = _folder.Open(id);
        made.Place("weak-lamp");
        made.Leave();
        _folder.Rewrite(id, save => save with
        {
            Workbenches = [save.Workbenches[0] with { Parts = [save.Workbenches[0].Parts[0] with { Burnt = new(["led"], [], false) }] }],
        });
        _folder.Part("weak-lamp", PlaythroughFolder.Lamp(10, "other"));
        _folder.NewProcess();

        using var played = _folder.Open(id);

        var ghost = Assert.Single(played.Build.Parts);
        Assert.NotNull(ghost.Ghost);
        Assert.True(ghost.IsBurntOut);
    }

    [Fact]
    public void A_control_gone_is_dropped_and_a_value_beyond_the_open_positions_comes_back_to_the_last()
    {
        var id = _folder.Create("base");
        var made = _folder.Open(id);
        made.Place("dial");
        made.Place("switch");
        made.Do(n => new SetControl(n, 1, 0, 3), n => new SetControl(n, 2, 0, 1));
        made.Leave();
        _folder.Part("dial", PlaythroughFolder.Dial(2));
        _folder.Part("switch", """{ "package": { "kind": "module", "pins": 2 }, "price": 1, "pins": ["1", "2"] }""");
        _folder.NewProcess();

        using var played = _folder.Open(id);

        Assert.Equal([1], played.Build.Parts[0].Controls);
        Assert.Empty(played.Build.Parts[1].Controls);
        Assert.Null(played.Build.Parts[1].Ghost);
    }

    [Fact]
    public void The_controls_of_a_ghost_do_not_operate_and_are_written_back()
    {
        var id = _folder.Create("base");
        var made = _folder.Open(id);
        made.Place("dial");
        made.Do(n => new SetControl(n, 1, 0, 3));
        made.Leave();
        File.Delete(Path.Combine(_folder.Mods.Folder("base"), "parts", "dial.json"));
        _folder.NewProcess();

        var played = _folder.Open(id);
        Assert.Equal("build.refused.no-such-control", played.Refusal(n => new SetControl(n, 1, 0, 0)));
        played.Leave();

        Assert.Equal(3, _folder.Read(id).Workbenches[0].Parts[0].Controls["speed"]);
    }
}
