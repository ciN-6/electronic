using Electronic.Contract;
using Electronic.Host.Mods;

namespace Electronic.Host.Tests;

/// <summary>The classes that the data of a part or a game mode names.</summary>
public sealed class ItemClassTests : IDisposable
{
    private const string Classes =
        """
        namespace Test
        {
            public sealed class Drawn : IPart { public void Draw(IPainter painter) { } }
            public sealed class Mode : IGameMode
            {
                public AvailableParts Available => AvailableParts.NoLimit;
                public Message? Exchange(CopyExchange exchange) => null;
                public void BuildChanged() { }
                public void PowerChanged(bool on) { }
            }
            internal sealed class Hidden : IPart { public void Draw(IPainter painter) { } }
            public sealed class Other { }
            public abstract class Base : IPart { public void Draw(IPainter painter) { } }
            public sealed class Asking : IPart { public Asking(int n) { } public void Draw(IPainter painter) { } }
            public sealed class Throwing : IPart, IGameMode
            {
                public Throwing() => throw new InvalidOperationException("boom");
                public void Draw(IPainter painter) { }
                public AvailableParts Available => AvailableParts.NoLimit;
                public Message? Exchange(CopyExchange exchange) => null;
                public void BuildChanged() { }
                public void PowerChanged(bool on) { }
            }
            public sealed class OnlyOnce : IGameMode
            {
                private static bool _made;
                public OnlyOnce() { if (_made) throw new InvalidOperationException("boom"); _made = true; }
                public AvailableParts Available => AvailableParts.NoLimit;
                public Message? Exchange(CopyExchange exchange) => null;
                public void BuildChanged() { }
                public void PowerChanged(bool on) { }
            }
            public sealed class Mod : IModClass { public void Register(IModRegistry registry) { } }
        }
        """;

    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    private LoadedMods Load(IModClass? program = null) => _mods.Load(program ?? new HostRegistration());

    private void CodeMod(string id)
    {
        _mods.Mod(id, TestMods.Code(id));
        _mods.Compile(id, id, Classes);
    }

    private void Part(string mod, string fields) =>
        _mods.Write(mod, "parts/led.json", $$"""{ "package": { "kind": "wire" }, "price": 1, {{fields}} }""");

    [Fact]
    public void A_part_and_a_game_mode_get_the_class_their_data_names()
    {
        CodeMod("alpha");
        Part("alpha", "\"class\": \"Test.Drawn\"");
        _mods.Write("alpha", "modes/free.json", """{ "class": "Test.Mode" }""");

        var loaded = Load();

        Assert.Empty(loaded.Refused);
        Assert.Equal("Test.Drawn", Assert.Single(loaded.Items(HostPoints.Parts)).Item.Part!.GetType().FullName);
        var mode = Assert.Single(loaded.Items(HostPoints.GameModes)).Item;
        Assert.Equal(("free", "mode.free"), (mode.Id, mode.NameKey));
        Assert.NotSame(mode.Class.Create(), mode.Class.Create());
    }

    [Fact]
    public void The_class_is_looked_up_in_the_mod_that_gave_the_field()
    {
        CodeMod("alpha");
        Part("alpha", "\"class\": \"Test.Drawn\"");
        CodeMod("bravo");
        Part("bravo", "\"price\": 2");

        var part = Assert.Single(Load().Items(HostPoints.Parts)).Item.Part!;

        Assert.Equal("alpha", part.GetType().Assembly.GetName().Name);
    }

    [Theory]
    [InlineData("Test.Nothing", "item-class-absent")]
    [InlineData("Test.Hidden", "item-class-unfit")]
    [InlineData("Test.Other", "item-class-unfit")]
    [InlineData("Test.Base", "item-class-unfit")]
    [InlineData("Test.Asking", "item-class-unfit")]
    [InlineData("Test.Throwing", "exception")]
    public void A_class_that_cannot_be_used_refuses_the_mod_that_names_it(string name, string why)
    {
        CodeMod("alpha");
        Part("alpha", "\"class\": \"Test.Drawn\"");
        CodeMod("bravo");
        Part("bravo", $"\"class\": \"{name}\"");

        var loaded = Load();

        var refused = loaded.Refusal("bravo", why);
        Assert.EndsWith("led.json", refused.File);
        Assert.Equal(["alpha"], loaded.Ids());
    }

    [Fact]
    public void A_mod_with_no_code_has_no_class()
    {
        _mods.Mod("alpha");
        Part("alpha", "\"class\": \"Test.Drawn\"");

        Load().Refusal("alpha", "item-class-absent");
    }

    [Fact]
    public void A_game_mode_needs_its_class()
    {
        _mods.Mod("alpha");
        _mods.Write("alpha", "modes/free.json", "{ }");

        var loaded = Load();

        Assert.Empty(loaded.Items(HostPoints.GameModes));
        Assert.Equal("class", Assert.Single(loaded.Logged("ignored-item")).Arg("field"));
    }

    [Fact]
    public void A_game_mode_whose_constructor_throws_refuses_its_mod_while_loading()
    {
        CodeMod("alpha");
        _mods.Write("alpha", "modes/free.json", """{ "class": "Test.Throwing" }""");

        var loaded = Load();

        var refused = loaded.Refusal("alpha", "exception");
        Assert.EndsWith("free.json", refused.File);
        Assert.Empty(loaded.Items(HostPoints.GameModes));
    }

    [Fact]
    public void A_constructor_that_throws_during_a_check_refuses_the_mod_of_the_field_and_after_loading_only_throws()
    {
        CodeMod("alpha");
        _mods.Write("alpha", "modes/free.json", """{ "class": "Test.OnlyOnce" }""");

        var kept = Load();
        var checkedAtLoad = Load(new Checking());

        Assert.ThrowsAny<Exception>(() => Assert.Single(kept.Items(HostPoints.GameModes)).Item.Class.Create());
        checkedAtLoad.Refusal("alpha", "exception");
    }

    private sealed class Checking : IModClass
    {
        private readonly HostRegistration _host = new();

        public void Register(IModRegistry registry) => _host.Register(registry);

        public void Check(IModItems items)
        {
            foreach (var mode in items.Items(HostPoints.GameModes))
                mode.Item.Class.Create();
        }
    }
}
