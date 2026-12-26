using Electronic.Contract;
using Electronic.Host.Logic;

namespace Electronic.Host.Tests;

/// <summary>What mods that take part in one playthrough may not both do, and what a mode that fails to begin gives.</summary>
public sealed class PlaythroughModsTests : IDisposable
{
    private readonly PlaythroughFolder _folder = new();

    public PlaythroughModsTests() => _folder.Base();

    public void Dispose() => _folder.Dispose();

    private void Mod(string id, string start)
    {
        _folder.Mods.Manifest(id, "1.0.0", "0.2.0", TestMods.Code(id), TestMods.Deps("base"));
        _folder.Mods.CompileClass(id, id, register: $$"""
            registry.Add(HostPoints.SavedStates, "{{id}}", new SavedStateData(context => { {{start}} return null; }));
            """);
    }

    [Theory]
    [InlineData("context.Handle<string>(_ => null);", "saves.command-taken")]
    [InlineData("context.Publish(\"x\");", "saves.state-type-taken")]
    [InlineData("context.Publish<string>(null);", "saves.state-type-taken")]
    [InlineData("try { context.Publish(\"x\"); } catch { }", "saves.state-type-taken")]
    public void The_second_mod_to_claim_a_type_is_refused_and_both_are_named(string start, string key)
    {
        Mod("alpha", start);
        Mod("bravo", start);
        var id = _folder.Create("base", "alpha", "bravo");

        var asked = Assert.IsType<PlaythroughAsks>(_folder.Opener.Open(id));

        var mod = Assert.Single(asked.Mods);
        Assert.Equal(("bravo", key), (mod.Id, mod.Reason.Key));
        Assert.Equal(("Name of alpha", "Name of bravo", "String"),
            (mod.Reason.Arg("first"), mod.Reason.Arg("second"), mod.Reason.Arg("type")));
        _folder.Open(id, "bravo").Dispose();
    }

    [Fact]
    public void A_mod_with_no_game_mode_takes_commands_and_publishes()
    {
        Mod("alpha", """
            context.Publish("ready");
            context.Handle<System.Text.StringBuilder>(text => { context.Publish(text.ToString()); return null; });
            """);
        var id = _folder.Create("base", "alpha");
        using var played = _folder.Open(id);

        played.Do(n => new ModCommand(n, new System.Text.StringBuilder("done")));

        Assert.Equal("done", played.Logic.Slice().States.Find<string>());
    }

    [Fact]
    public void A_handler_of_a_mod_that_throws_is_named_and_nothing_is_saved()
    {
        Mod("alpha", "context.Handle<string>(_ => throw new InvalidOperationException(\"boom\"));");
        var id = _folder.Create("base", "alpha");
        using var played = _folder.Open(id);
        var file = File.ReadAllBytes(_folder.File(id));
        played.Place("board");

        played.Logic.Send(n => new ModCommand(n, "go"));
        played.Logic.Send(n => new Leave(n));
        played.Logic.Wait(TimeSpan.FromMinutes(5));

        var events = played.Logic.Events();
        var failed = Assert.Single(events.OfType<LogicFailed>()).Reason;
        Assert.Equal(("logic.handler-failed", "alpha", "boom"), (failed.Key, failed.Arg("mod"), failed.Arg("message")));
        Assert.Equal(file, File.ReadAllBytes(_folder.File(id)));
    }

    [Fact]
    public void A_mode_that_throws_as_it_begins_does_not_open()
    {
        _folder.Mods.Manifest("alpha", "1.0.0", "0.2.0", TestMods.Code("alpha"), TestMods.Deps("base"));
        _folder.Mods.Compile("alpha", "alpha", """
            namespace Test
            {
                public sealed class Mod : IModClass
                {
                    public void Register(IModRegistry registry) { }
                    public void Check(IModItems items) { }
                }

                public sealed class Mode : IGameMode
                {
                    public void Begin(IPlaythroughContext context) => throw new InvalidOperationException("no start");
                    public AvailableParts Available => AvailableParts.NoLimit;
                    public Message Exchange(CopyExchange exchange) => null;
                    public void BuildChanged() { }
                    public void PowerChanged(bool on) { }
                }
            }
            """);
        _folder.Mods.Write("alpha", "modes/begins.json", """{ "class": "Test.Mode" }""");
        var id = _folder.Create("base", "alpha");

        var refused = Assert.IsType<PlaythroughRefused>(_folder.Opener.Open(id)).Reason;

        Assert.Equal(("saves.mode-not-made", "no start"), (refused.Key, refused.Arg("message")));
    }
}
