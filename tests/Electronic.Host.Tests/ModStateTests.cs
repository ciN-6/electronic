using System.Text.Json;
using Electronic.Host.Logic;
using Electronic.Host.Saves;

namespace Electronic.Host.Tests;

/// <summary>What a mod keeps in a playthrough, and what a mod that fails leaves of it.</summary>
public sealed class ModStateTests : IDisposable
{
    // The state keeps a text: "throw-read" and "throw-write" make it fail. The mode asks to save when a cell is taken,
    // and throws when a switch is.
    private const string Code = """
        using System.Text.Json;

        namespace Test
        {
            public sealed class Mod : IModClass
            {
                internal static IPlaythroughContext Context;

                public void Register(IModRegistry registry) =>
                    registry.Add(HostPoints.SavedStates, "keeper", new SavedStateData(context => { Context = context; return new State(); }));

                public void Check(IModItems items) { }
            }

            internal sealed class State : ISavedState
            {
                private string _text = "new";

                public void Read(SavedData data)
                {
                    var text = data.Json.GetProperty("text").GetString();
                    if (text == "throw-read") throw new InvalidOperationException("cannot read");
                    _text = text.StartsWith("throw") ? text : text + " read from " + data.Version;
                }

                public JsonElement Write() => _text == "throw-write"
                    ? throw new InvalidOperationException("cannot write")
                    : JsonSerializer.SerializeToElement(new Dictionary<string, string> { ["text"] = _text });
            }

            public sealed class Mode : IGameMode
            {
                public AvailableParts Available => AvailableParts.NoLimit;

                public Message Exchange(CopyExchange exchange)
                {
                    foreach (var copy in exchange.Taken)
                    {
                        if (copy.PartId == "cell") Mod.Context.AskToSave();
                        if (copy.PartId == "switch") throw new InvalidOperationException("no switch");
                    }

                    return null;
                }

                public void BuildChanged() { }

                public void PowerChanged(bool on) { }
            }
        }
        """;

    private readonly GameFolder _folder = new();

    public ModStateTests()
    {
        _folder.Base();
        Keeper("1.2.0");
    }

    public void Dispose() => _folder.Dispose();

    private void Keeper(string version)
    {
        _folder.Mods.Manifest("keeper", version, "0.1.0", TestMods.Code("keeper"), TestMods.Deps("base"));
        _folder.Mods.Compile("keeper", "keeper", Code);
        _folder.Mods.Write("keeper", "modes/kept.json", """{ "class": "Test.Mode" }""");
    }

    private string Saved()
    {
        var id = _folder.Create("base", "keeper");
        _folder.Open(id).Leave();
        _folder.NewProcess();
        return id;
    }

    private void Keep(string id, string version, string text) => _folder.Rewrite(id, save => save with
    {
        Mode = null,
        States = new Dictionary<string, SavedState>
        {
            ["keeper"] = new(version, JsonSerializer.SerializeToElement(new { text })),
        },
    });

    private (string Version, string Text) Kept(string id)
    {
        var state = _folder.Read(id).States["keeper"];
        return (state.Version, state.Data.GetProperty("text").GetString()!);
    }

    [Fact]
    public void A_mod_gives_its_state_and_reads_it_back()
    {
        var id = Saved();
        Assert.Equal(("1.2.0", "new"), Kept(id));

        _folder.Open(id).Leave();

        Assert.Equal(("1.2.0", "new read from 1.2.0"), Kept(id));
    }

    [Theory]
    [InlineData("1.0.0")]
    [InlineData("1.5.0")]
    [InlineData("0.9.0")]
    public void A_state_of_another_minor_or_of_an_older_major_is_read(string version)
    {
        var id = Saved();
        Keep(id, version, "old");

        _folder.Open(id).Leave();

        Assert.Equal(("1.2.0", "old read from " + version), Kept(id));
    }

    [Fact]
    public void A_state_of_a_newer_major_is_left_as_it_is_and_its_mod_counts_as_missing()
    {
        var id = Saved();
        Keep(id, "2.0.0", "throw-read");

        var asked = Assert.IsType<PlaythroughAsks>(_folder.Opener.Open(id));
        var mod = Assert.Single(asked.Mods);
        Assert.Equal(("keeper", "saves.state-too-new"), (mod.Id, mod.Reason.Key));
        _folder.Open(id, "keeper").Leave();

        Assert.Equal(("2.0.0", "throw-read"), Kept(id));
        Assert.Equal(ModUse.Missing, _folder.Read(id).Mods.Single(each => each.Id == "keeper").Use);
    }

    [Fact]
    public void The_state_of_a_missing_mod_is_written_back_and_comes_back()
    {
        var id = Saved();
        Keep(id, "1.0.0", "old");
        var folder = _folder.Mods.Folder("keeper");
        Directory.Move(folder, folder + ".away");

        _folder.Open(id, "keeper").Leave();

        Assert.Equal(("1.0.0", "old"), Kept(id));
        Directory.Move(folder + ".away", folder);
        _folder.NewProcess();
        _folder.Open(id).Leave();
        Assert.Equal(("1.2.0", "old read from 1.0.0"), Kept(id));
    }

    [Fact]
    public void A_mod_that_throws_while_it_reads_is_refused_asked_and_its_state_survives()
    {
        var id = Saved();
        Keep(id, "1.0.0", "throw-read");

        var asked = Assert.IsType<PlaythroughAsks>(_folder.Opener.Open(id));
        var mod = Assert.Single(asked.Mods);
        Assert.Equal(("keeper", "Name of keeper", "saves.state-unread"), (mod.Id, mod.Name, mod.Reason.Key));
        Assert.Equal("keeper", Assert.Single(asked.Accepting));
        // Accepted, it opens in the same process.
        _folder.Open(id, "keeper").Leave();

        Assert.Equal(("1.0.0", "throw-read"), Kept(id));
    }

    [Fact]
    public void A_mod_that_throws_while_it_reads_is_not_asked_about_once_accepted()
    {
        var id = Saved();
        Keep(id, "1.0.0", "throw-read");

        _folder.Open(id, "keeper").Leave();

        Assert.Equal(("1.0.0", "throw-read"), Kept(id));
    }

    [Fact]
    public void A_mod_that_throws_while_it_writes_stops_the_logic_and_leaves_the_file()
    {
        var id = Saved();
        Keep(id, "1.0.0", "throw-write");
        var file = File.ReadAllBytes(_folder.File(id));
        using var game = _folder.Open(id);
        game.Place("board");

        game.Logic.Send(n => new Leave(n));
        game.Logic.Wait(TimeSpan.FromMinutes(5));

        var events = game.Logic.Events();
        var failed = Assert.Single(events.OfType<LogicFailed>()).Reason;
        Assert.Equal(("logic.state-failed", "keeper"), (failed.Key, failed.Arg("mod")));
        Assert.Empty(events.OfType<PlaythroughLeft>());
        Assert.Equal(file, File.ReadAllBytes(_folder.File(id)));
    }

    [Fact]
    public void A_mode_that_throws_stops_the_logic_and_leaves_the_file()
    {
        var id = Saved();
        var file = File.ReadAllBytes(_folder.File(id));
        using var game = _folder.Open(id);
        game.Place("board");

        game.Logic.Send(n => TestParts.Place(n, "switch"));
        game.Logic.Wait(TimeSpan.FromMinutes(5));
        game.Logic.Send(n => new Leave(n));
        game.Logic.RunSlice();

        var failed = Assert.Single(game.Logic.Events().OfType<LogicFailed>()).Reason;
        Assert.Equal(("logic.mode-failed", "keeper"), (failed.Key, failed.Arg("mod")));
        Assert.Equal(file, File.ReadAllBytes(_folder.File(id)));
    }

    [Fact]
    public void A_mod_that_asks_is_saved_at_the_end_of_the_slice()
    {
        var id = Saved();
        using var game = _folder.Open(id);

        game.Place("board");
        Assert.Empty(_folder.Read(id).Workbenches[0].Parts);
        game.Place("cell");

        Assert.Equal(2, _folder.Read(id).Workbenches[0].Parts.Count);
    }
}
