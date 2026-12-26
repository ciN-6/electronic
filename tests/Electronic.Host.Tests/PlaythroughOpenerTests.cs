using Electronic.Contract;
using Electronic.Host.Saves;

namespace Electronic.Host.Tests;

/// <summary>Opening a playthrough: what it asks, what it refuses, and the mods it loads.</summary>
public sealed class PlaythroughOpenerTests : IDisposable
{
    private readonly PlaythroughFolder _folder = new();

    public PlaythroughOpenerTests() => _folder.Base();

    public void Dispose() => _folder.Dispose();

    private void Mode(string mod, string mode = "career", params string[] members)
    {
        _folder.Mods.Mod(mod, [TestMods.Code(mod), .. members]);
        _folder.Mods.Compile(mod, mod, """
            namespace Test
            {
                public sealed class Mod : IModClass
                {
                    public void Register(IModRegistry registry) { }
                    public void Check(IModItems items) { }
                }

                public sealed class Mode : IGameMode
                {
                    public AvailableParts Available => AvailableParts.NoLimit;
                    public Message Exchange(CopyExchange exchange) => null;
                    public void BuildChanged() { }
                    public void PowerChanged(bool on) { }
                }
            }
            """);
        _folder.Mods.Write(mod, $"modes/{mode}.json", """{ "class": "Test.Mode" }""");
    }

    private void Remove(string mod) => Directory.Delete(_folder.Mods.Folder(mod), recursive: true);

    private void Free(string id)
    {
        Assert.Null(_folder.Saves.Open(id, out var open));
        open!.Dispose();
    }

    [Fact]
    public void A_new_playthrough_is_written_with_its_mods_its_mode_and_an_empty_workbench()
    {
        Mode("rules");

        var id = _folder.Create("base", "rules");

        var save = _folder.Read(id);
        Assert.Equal(("Game", new SavedMode("career", "rules")), (save.Name, save.Mode));
        Assert.Equal([("base", ModUse.Loaded), ("rules", ModUse.Loaded)], save.Mods.Select(mod => (mod.Id, mod.Use)));
        var bench = Assert.Single(save.Workbenches);
        Assert.Equal((1, 0), (bench.NextId, bench.Parts.Count));
        Assert.Null(_folder.Opener.Loaded);
    }

    [Fact]
    public void A_new_playthrough_with_a_mod_that_cannot_load_or_an_unknown_mode_is_refused()
    {
        _folder.Mods.Mod("needy", TestMods.Deps("absent"));

        Assert.Equal("saves.mod-refused", _folder.Opener.Create("Game", ["needy"], null, out var id)!.Key);
        Assert.Null(id);
        Assert.Equal("saves.no-such-mode", _folder.Opener.Create("Game", ["base"], "career", out _)!.Key);
        Assert.Empty(_folder.Saves.List());
    }

    [Fact]
    public void A_playthrough_that_is_gone_is_refused()
    {
        Assert.Equal("saves.gone", Assert.IsType<PlaythroughRefused>(_folder.Opener.Open("playthrough-9")).Reason.Key);
    }

    [Fact]
    public void Without_the_mod_of_its_mode_it_does_not_open_and_the_mod_is_named()
    {
        Mode("rules");
        var id = _folder.Create("base", "rules");
        Remove("rules");

        var refused = Assert.IsType<PlaythroughRefused>(_folder.Opener.Open(id, new HashSet<string> { "rules" }));

        Assert.Equal(("saves.mode-missing", "Name of rules"), (refused.Reason.Key, refused.Reason.Arg("mod")));
        Free(id);
    }

    [Fact]
    public void When_the_mod_of_its_mode_is_refused_it_does_not_open_and_the_reason_is_said()
    {
        Mode("rules");
        var id = _folder.Create("base", "rules");
        _folder.Mods.Manifest("rules", "1.0.0", "9.0.0", TestMods.Code("rules"));

        var refused = Assert.IsType<PlaythroughRefused>(_folder.Opener.Open(id)).Reason;

        Assert.Equal(("saves.mode-out", "Name of rules"), (refused.Key, refused.Arg("mod")));
        var reason = Assert.IsType<NestedArgument>(refused.Arguments.Single(each => each.Name == "reason"));
        Assert.Equal("mods.refused.host-version", reason.Message.Key);
        Free(id);
    }

    [Fact]
    public void Two_mods_that_clash_are_each_offered_and_making_it_with_both_says_why()
    {
        _folder.Mods.Mod("alpha", TestMods.After("bravo"));
        _folder.Mods.Mod("bravo", TestMods.After("alpha"));

        var refused = _folder.Opener.Create("Game", ["alpha", "bravo"], null, out var id)!;

        Assert.Null(id);
        Assert.Equal(("saves.mod-refused", "Name of alpha"), (refused.Key, refused.Arg("mod")));
        var reason = Assert.IsType<NestedArgument>(refused.Arguments.Single(each => each.Name == "reason"));
        Assert.Equal("mods.refused.circle", reason.Message.Key);
    }

    [Fact]
    public void When_another_mod_gives_the_class_of_the_mode_it_does_not_open_and_that_one_is_named()
    {
        Mode("rules");
        var id = _folder.Create("base", "rules");
        Mode("other", members: TestMods.Deps("rules"));
        _folder.Rewrite(id, save => save with { Mods = [.. save.Mods, new("other", "Other", "1.0.0", ModUse.Loaded)] });

        var refused = Assert.IsType<PlaythroughRefused>(_folder.Opener.Open(id));

        Assert.Equal(("saves.mode-other-mod", "Other"), (refused.Reason.Key, refused.Reason.Arg("mod")));
        Free(id);
    }

    [Fact]
    public void The_mods_out_are_asked_about_and_cancelling_leaves_it_free()
    {
        _folder.Mods.Mod("extra");
        _folder.Mods.Mod("more", TestMods.Deps("extra"));
        var id = _folder.Create("base", "more");
        Remove("extra");

        var asked = Assert.IsType<PlaythroughAsks>(_folder.Opener.Open(id));

        Assert.Equal(
            [("extra", "Name of extra", "saves.mod-not-installed"), ("more", "Name of more", "mods.refused.dependencies")],
            asked.Mods.Select(mod => (mod.Id, mod.Name, mod.Reason.Key)).Order());
        Assert.Null(_folder.Opener.Loaded);
        Free(id);
    }

    [Fact]
    public void A_mod_refused_while_loading_is_asked_about_and_an_accepted_one_is_not_again()
    {
        _folder.Mods.Mod("faulty", TestMods.Code("faulty"));
        _folder.Mods.CompileClass("faulty", "faulty", register: """throw new InvalidOperationException("broken");""");
        _folder.Mods.Mod("extra");
        var id = _folder.Create("base", "extra");
        _folder.Rewrite(id, save => save with { Mods = [.. save.Mods, new("faulty", "Faulty", "1.0.0", ModUse.Loaded)] });
        Remove("extra");

        var first = Assert.IsType<PlaythroughAsks>(_folder.Opener.Open(id));
        Assert.Equal(["extra"], first.Mods.Select(mod => mod.Id));
        var then = Assert.IsType<PlaythroughAsks>(_folder.Opener.Open(id, first.Accepting));
        Assert.Equal(["faulty"], then.Mods.Select(mod => mod.Id));
        Free(id);

        using var played = new PlayedPlaythrough(Assert.IsType<PlaythroughOpened>(_folder.Opener.Open(id, then.Accepting)));
    }

    [Fact]
    public void Other_mods_than_those_loaded_need_a_restart()
    {
        _folder.Mods.Mod("extra");
        var plain = _folder.Create("base");
        var more = _folder.Create("base", "extra");
        _folder.Open(plain).Leave();

        var restart = Assert.IsType<PlaythroughRestarts>(_folder.Opener.Open(more, new HashSet<string> { "gone" }));

        Assert.Equal((more, "gone"), (restart.Id, Assert.Single(restart.Accepted)));
        Free(more);
        _folder.NewProcess();
        _folder.Open(more).Leave();
    }

    [Fact]
    public void The_same_mods_are_used_again_without_loading_them()
    {
        var first = _folder.Create("base");
        var second = _folder.Create("base");
        var played = _folder.Open(first);
        played.Leave();

        using var again = _folder.Open(second);

        Assert.Same(played.Opened.Mods, again.Opened.Mods);
    }

    [Fact]
    public void Another_version_of_the_same_mods_needs_a_restart()
    {
        var id = _folder.Create("base");
        _folder.Open(id).Leave();
        _folder.Mods.Manifest("base", "1.1.0", "0.1.0");

        Assert.IsType<PlaythroughRestarts>(_folder.Opener.Open(id));
    }

    [Fact]
    public void It_says_that_it_opens_from_the_copy_beside_the_file()
    {
        var id = _folder.Create("base");
        _folder.Open(id).Leave();
        File.WriteAllText(_folder.File(id), "cut");

        using var played = _folder.Open(id);

        Assert.True(played.Opened.File.FromBackup);
    }
}
