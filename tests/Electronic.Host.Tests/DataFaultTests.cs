using Electronic.Contract;

namespace Electronic.Host.Tests;

/// <summary>Which mod a fault of the merged data refuses.</summary>
public sealed class DataFaultTests : IDisposable
{
    private readonly TestMods _mods = new();

    public DataFaultTests()
    {
        _mods.Mod("alpha");
        _mods.Mod("bravo");
        _mods.Mod("charlie");
    }

    public void Dispose() => _mods.Dispose();

    private string Thing(string mod, string json) => _mods.Write(mod, "things/lamp.json", json);

    [Theory]
    [InlineData("""{ "pirce": 1 }""", "pirce")]
    [InlineData("""{ "size": { "width": 1, "depth": 2 } }""", "size.depth")]
    [InlineData("""{ "grades": { "fast": { "price": 1, "speed": 2 } } }""", "grades.fast.speed")]
    [InlineData("""{ "tags": [ [ { "name": "a", "x": 1 } ] ] }""", "tags.0.0.x")]
    public void An_unknown_field_at_any_depth_refuses_the_mod_that_gave_it(string json, string field)
    {
        Thing("alpha", """{ "name": "Lamp", "price": 8 }""");
        var path = Thing("bravo", json);
        Thing("charlie", """{ "price": 2 }""");

        var loaded = _mods.Load(new HostMod());

        var refused = loaded.Refusal("bravo", "unknown-data-field");
        Assert.Equal(("things", "lamp", field), (refused.Reason.Arg("point"), refused.Reason.Arg("item"), refused.Reason.Arg("field")));
        Assert.Equal(path, refused.File);
        Assert.Equal(new Thing("Lamp", 2), loaded.Thing("lamp"));
    }

    [Theory]
    [InlineData("""{ "price": "cheap" }""", "price")]
    [InlineData("""{ "name": 3 }""", "name")]
    [InlineData("""{ "size": [] }""", "size")]
    [InlineData("""{ "size": { "width": 1.5 } }""", "size.width")]
    [InlineData("""{ "grades": { "fast": 1 } }""", "grades.fast")]
    [InlineData("""{ "tags": "a" }""", "tags")]
    [InlineData("""{ "tags": [1] }""", "tags.0")]
    public void A_wrong_JSON_type_refuses_the_mod_that_gave_the_field(string json, string field)
    {
        Thing("alpha", """{ "name": "Lamp", "price": 8 }""");
        Thing("bravo", json);
        Thing("charlie", """{ "needs": "socket" }""");

        var refused = _mods.Load(new HostMod()).Refusal("bravo", "wrong-value");

        Assert.Equal(field, refused.Reason.Arg("field"));
    }

    [Fact]
    public void A_value_the_reader_refuses_refuses_the_mod_that_gave_it()
    {
        Thing("alpha", """{ "name": "Lamp", "price": 8 }""");
        Thing("bravo", """{ "price": -1 }""");
        Thing("charlie", """{ "name": "Light" }""");

        var reason = _mods.Load(new HostMod()).Refusal("bravo", "refused-value").Reason;

        Assert.Equal(("price", "test.negative"), (reason.Arg("field"), reason.Arg("reason")));
    }

    [Fact]
    public void A_change_to_an_item_nobody_gave_is_ignored_and_logged()
    {
        Thing("alpha", """{ "price": 8, "pirce": 1 }""");
        Thing("bravo", """{ "size": { "width": 1 } }""");

        var loaded = _mods.Load(new HostMod());

        Assert.Empty(loaded.Refused);
        Assert.Empty(loaded.ThingIds());
        var log = Assert.Single(loaded.Logged("ignored-item"));
        Assert.Equal(("lamp", "alpha,bravo", "name"), (log.Arg("item"), log.Arg("mods"), log.Arg("field")));
        Assert.Empty(loaded.Logged("override"));
    }

    [Theory]
    [InlineData("""{ "name": null }""", "name")]
    [InlineData("""{ "size": { "height": 2 } }""", "size.width")]
    public void A_mod_that_breaks_an_item_that_was_whole_is_refused(string json, string field)
    {
        Thing("alpha", """{ "name": "Lamp", "price": 8 }""");
        Thing("bravo", json);
        Thing("charlie", """{ "price": 2 }""");

        var loaded = _mods.Load(new HostMod());

        Assert.Equal(field, loaded.Refusal("bravo", "missing-field-broken").Reason.Arg("field"));
        Assert.Equal(new Thing("Lamp", 2), loaded.Thing("lamp"));
    }

    [Theory]
    [InlineData("InvalidOperationException")]
    [InlineData("MissingFieldException")]
    public void Any_other_exception_of_a_reader_refuses_the_owner_of_the_point(string exception)
    {
        _mods.Mod("owner", TestMods.Code("Owner"));
        _mods.CompileClass("owner", "Owner",
            "registry.Open(new ExtensionPoint<int>(\"numbers\"), \"counts\", new R());",
            members: $"class R : IItemReader<int> {{ public int Read(ItemFields f) => throw new {exception}(\"boom\"); }}");
        _mods.Mod("user", TestMods.After("owner"));
        _mods.Write("user", "counts/a.json", "{}");

        var loaded = _mods.Load();

        Assert.Equal(exception, loaded.Refusal("owner", "exception").Reason.Arg("type"));
        Assert.Contains("user", loaded.Ids());
    }

    [Fact]
    public void A_getter_that_finds_nothing_has_asked_for_the_field()
    {
        Thing("alpha", """{ "name": "Lamp", "price": 8, "size": { "width": 1 } }""");

        Assert.Equal("1x", _mods.Load(new HostMod()).Thing("lamp").Size);
    }
}
