using Electronic.Contract;

namespace Electronic.Host.Tests;

/// <summary>Every mod that brought or changed an item: a part placed with it belongs to them (ADR-0005).</summary>
public sealed class GiversTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    [Fact]
    public void The_givers_of_a_merged_item_are_the_mods_of_its_files_in_load_order()
    {
        Thing("charlie", """{ "name": "Lamp", "price": 1 }""");
        Thing("bravo", """{ "price": 2 }""", TestMods.After("charlie"));
        _mods.Mod("delta");

        Assert.Equal(["charlie", "bravo"], Givers());
    }

    [Fact]
    public void A_mod_that_only_takes_a_field_out_is_a_giver()
    {
        Thing("alpha", """{ "name": "Lamp", "price": 1, "needs": "x" }""");
        Thing("bravo", """{ "needs": null }""");

        Assert.Equal(["alpha", "bravo"], Givers());
    }

    [Fact]
    public void The_giver_of_an_item_made_by_code_is_its_mod_alone()
    {
        _mods.Mod("alpha", TestMods.Code("alpha"));
        _mods.CompileClass("alpha", "alpha", members: """
            public sealed class Free : IGameMode
            {
                public AvailableParts Available => AvailableParts.NoLimit;
                public Message? Exchange(CopyExchange exchange) => null;
                public void BuildChanged() { }
                public void PowerChanged(bool on) { }
            }
            """);
        _mods.Write("alpha", "modes/free.json", """{ "class": "Test.Mod+Free" }""");
        _mods.Mod("bravo", TestMods.Code("bravo"));
        _mods.CompileClass("bravo", "bravo",
            register: """registry.Add(HostPoints.GameModes, "free", new GameModeData("free", new ItemClass<IGameMode>(() => null!)));""");

        var loaded = _mods.Load(new HostRegistration());

        Assert.Equal(["bravo"], loaded.GiversOf(HostPoints.GameModes, "free"));
    }

    [Fact]
    public void An_item_taken_out_then_given_again_owes_nothing_to_those_before()
    {
        Thing("alpha", """{ "name": "Lamp", "price": 1 }""");
        Thing("bravo", "null");
        Thing("charlie", """{ "name": "Lamp", "price": 3 }""");

        Assert.Equal(["charlie"], Givers());
    }

    [Fact]
    public void A_playthrough_carries_the_givers_of_each_part()
    {
        _mods.Mod("alpha");
        _mods.Write("alpha", "parts/wire.json", """{ "package": { "kind": "wire" }, "price": 1 }""");
        _mods.Mod("bravo");
        _mods.Write("bravo", "parts/wire.json", """{ "price": 2 }""");

        var playthrough = Playthrough.From(_mods.Load(new HostRegistration()));

        Assert.Equal(["alpha", "bravo"], playthrough.PartGivers["wire"]);
    }

    private void Thing(string mod, string json, params string[] members)
    {
        _mods.Mod(mod, members);
        _mods.Write(mod, "things/lamp.json", json);
    }

    private IReadOnlyList<string> Givers() => _mods.Load(new HostMod()).GiversOf(HostMod.Things, "lamp");
}
