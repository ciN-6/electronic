using System.Text.Json;
using Electronic.Contract;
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
                    if (data.Json.ValueKind != JsonValueKind.Object) return;
                    var text = data.Json.GetProperty("text").GetString();
                    if (text == "throw-read") throw new InvalidOperationException("cannot read");
                    _text = text.StartsWith("throw") || text.StartsWith("write") ? text : text + " read from " + data.Version;
                }

                public JsonElement Write() => _text switch
                {
                    "throw-write" => throw new InvalidOperationException("cannot write"),
                    // What a mod can hand over and no file can hold.
                    "write-comment" => Parsed("{ /* no */ }"u8.ToArray()),
                    "write-comma" => Parsed("[1,]"u8.ToArray()),
                    "write-deep" => Parsed(Nested(65)),
                    "write-bytes" => Parsed([(byte)'"', 0xff, (byte)'"']),
                    "write-deepest" => Parsed(Nested(64)),
                    _ => JsonSerializer.SerializeToElement(new Dictionary<string, string> { ["text"] = _text }),
                };

                private static byte[] Nested(int depth) =>
                    System.Text.Encoding.UTF8.GetBytes(new string('[', depth) + new string(']', depth));

                private static JsonElement Parsed(byte[] json) => JsonDocument.Parse(json, new JsonDocumentOptions
                {
                    CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, MaxDepth = 200,
                }).RootElement;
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

    private readonly PlaythroughFolder _folder = new();

    public ModStateTests()
    {
        _folder.Base();
        Keeper("1.2.0");
    }

    public void Dispose() => _folder.Dispose();

    private void Keeper(string version, string code = Code, string assembly = "keeper")
    {
        _folder.Mods.Manifest("keeper", version, "0.1.0", TestMods.Code(assembly), TestMods.Deps("base"));
        _folder.Mods.Compile("keeper", assembly, code);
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
        using var played = _folder.Open(id);
        played.Place("board");

        played.Logic.Send(n => new Leave(n));
        played.Logic.Wait(TimeSpan.FromMinutes(5));

        var events = played.Logic.Events();
        var failed = Assert.Single(events.OfType<LogicFailed>()).Reason;
        Assert.Equal(("logic.state-failed", "keeper"), (failed.Key, failed.Arg("mod")));
        Assert.Empty(events.OfType<PlaythroughLeft>());
        Assert.Equal(file, File.ReadAllBytes(_folder.File(id)));
    }

    [Theory]
    [InlineData("write-comment")]
    [InlineData("write-comma")]
    [InlineData("write-deep")]
    [InlineData("write-bytes")]
    public void A_state_no_file_can_hold_is_the_fault_of_its_mod_and_leaves_the_file(string text)
    {
        var id = Saved();
        Keep(id, "1.0.0", text);
        var file = File.ReadAllBytes(_folder.File(id));
        using var played = _folder.Open(id);

        played.Logic.Send(n => new Leave(n));
        played.Logic.RunSlice();

        var failed = Assert.Single(played.Logic.Events().OfType<LogicFailed>()).Reason;
        Assert.Equal(("logic.state-failed", "keeper"), (failed.Key, failed.Arg("mod")));
        Assert.Equal(file, File.ReadAllBytes(_folder.File(id)));
    }

    [Fact]
    public void A_state_nested_as_deep_as_a_file_holds_is_written_and_read_again()
    {
        var id = Saved();
        Keep(id, "1.0.0", "write-deepest");

        _folder.Open(id).Leave();

        Assert.Equal(JsonValueKind.Array, _folder.Read(id).States["keeper"].Data.ValueKind);
        _folder.Open(id).Leave();
    }

    [Fact]
    public void A_mod_updated_since_it_threw_while_reading_is_tried_again_after_a_restart()
    {
        var id = Saved();
        Keep(id, "1.0.0", "throw-read");
        Assert.IsType<PlaythroughAsks>(_folder.Opener.Open(id));

        // Under another name: this process would give the old image again for the old path.
        Keeper("1.3.0", Code.Replace("text == \"throw-read\"", "text == \"fixed\""), "keeper-fixed");

        Assert.IsType<PlaythroughRestarts>(_folder.Opener.Open(id));
        _folder.NewProcess();
        _folder.Open(id).Leave();
        Assert.Equal(("1.3.0", "throw-read"), Kept(id));
    }

    [Theory]
    [InlineData("throw-read", "1.0.0", "saves.state-unread")]
    [InlineData("old", "2.0.0", "saves.state-too-new")]
    public void When_the_mod_of_the_mode_is_there_and_cannot_be_loaded_the_reason_is_said(
        string text, string version, string reason)
    {
        var id = Saved();
        Keep(id, version, text);
        _folder.Rewrite(id, save => save with { Mode = new("kept", "keeper") });

        var refused = Assert.IsType<PlaythroughRefused>(_folder.Opener.Open(id, new HashSet<string> { "keeper" })).Reason;

        Assert.Equal(("saves.mode-out", "Name of keeper"), (refused.Key, refused.Arg("mod")));
        Assert.Equal(reason, Assert.IsType<NestedArgument>(refused.Arguments.Single(each => each.Name == "reason")).Message.Key);
    }

    [Fact]
    public void A_mode_that_throws_stops_the_logic_and_leaves_the_file()
    {
        var id = Saved();
        var file = File.ReadAllBytes(_folder.File(id));
        using var played = _folder.Open(id);
        played.Place("board");

        played.Logic.Send(n => TestParts.Place(n, "switch"));
        played.Logic.Wait(TimeSpan.FromMinutes(5));
        played.Logic.Send(n => new Leave(n));
        played.Logic.RunSlice();

        var failed = Assert.Single(played.Logic.Events().OfType<LogicFailed>()).Reason;
        Assert.Equal(("logic.mode-failed", "keeper"), (failed.Key, failed.Arg("mod")));
        Assert.Equal(file, File.ReadAllBytes(_folder.File(id)));
    }

    [Fact]
    public void A_mod_that_asks_is_saved_at_the_end_of_the_slice()
    {
        var id = Saved();
        using var played = _folder.Open(id);

        played.Place("board");
        Assert.Empty(_folder.Read(id).Workbenches[0].Parts);
        played.Place("cell");

        Assert.Equal(2, _folder.Read(id).Workbenches[0].Parts.Count);
    }
}
