namespace Electronic.Host.Tests;

/// <summary>The files of one item, merged in load order by the rule of RFC 7396.</summary>
public sealed class MergeTests : IDisposable
{
    private readonly TestMods _mods = new();

    public MergeTests()
    {
        _mods.Mod("alpha");
        _mods.Mod("bravo");
        _mods.Mod("charlie");
    }

    public void Dispose() => _mods.Dispose();

    private void Thing(string mod, string json, string id = "lamp") => _mods.Write(mod, $"things/{id}.json", json);

    private Thing Merged() => _mods.Load(new HostMod()).Thing("lamp");

    [Fact]
    public void What_the_last_mod_says_wins_and_what_it_does_not_say_stays()
    {
        Thing("alpha", """{ "name": "Lamp", "price": 8, "size": { "width": 2, "height": 3 } }""");
        Thing("bravo", """{ "price": 6, "size": { "height": 4 } }""");

        Assert.Equal(new Thing("Lamp", 6, Size: "2x4"), Merged());
    }

    [Fact]
    public void Two_mods_that_change_different_fields_both_take_effect()
    {
        Thing("alpha", """{ "name": "Lamp", "price": 8 }""");
        Thing("bravo", """{ "price": 6 }""");
        Thing("charlie", """{ "name": "Light" }""");

        Assert.Equal(new Thing("Light", 6), Merged());
    }

    [Theory]
    [InlineData("""["c"]""", "c")]
    [InlineData("""[null, ["x", null], { "name": "o" }]""", "- [x,-] o")]
    public void A_list_is_replaced_whole_and_keeps_its_nulls(string list, string expected)
    {
        Thing("alpha", """{ "name": "Lamp", "price": 8, "tags": ["a", "b"] }""");
        Thing("bravo", $$"""{ "tags": {{list}} }""");

        Assert.Equal(expected, Merged().Tags);
    }

    [Fact]
    public void Null_takes_out_a_field_or_an_entry_and_the_order_is_kept_with_new_ones_last()
    {
        Thing("alpha", """
            { "name": "Lamp", "price": 8, "needs": "socket",
              "grades": { "slow": { "price": 1 }, "plain": { "price": 2 }, "fast": { "price": 3 } } }
            """);
        Thing("bravo", """
            { "needs": null, "grades": { "new": { "price": 4, "gone": null }, "slow": null, "fast": { "price": 5 } } }
            """);

        var thing = Merged();

        Assert.Equal(("", "plain=2 fast=5 new=4"), (thing.Needs, thing.Grades));
    }

    [Fact]
    public void A_file_that_holds_only_null_takes_the_item_out_and_a_later_one_starts_from_nothing()
    {
        Thing("alpha", """{ "name": "Lamp", "price": 8 }""");
        Thing("alpha", """{ "name": "Bulb", "price": 1 }""", "bulb");
        Thing("bravo", "null");
        Thing("bravo", "null", "bulb");
        Thing("charlie", """{ "price": 2 }""", "bulb");
        Thing("charlie", """{ "name": "Lamp 2", "price": 2 }""");

        var loaded = _mods.Load(new HostMod());

        Assert.Equal(["lamp"], loaded.ThingIds());
        Assert.Equal(new Thing("Lamp 2", 2), loaded.Thing("lamp"));
        Assert.Equal("name", Assert.Single(loaded.Logged("ignored-item")).Arg("field"));
        Assert.Equal(2, loaded.Logged("removed").Length);
    }

    [Theory]
    [InlineData("null", "nothing-to-remove")]
    [InlineData("""{ "needs": null }""", "nothing-to-remove-field")]
    public void Null_with_nothing_to_take_out_is_ignored_and_logged(string json, string what)
    {
        if (json != "null")
            Thing("alpha", """{ "name": "Lamp", "price": 8 }""");
        Thing("bravo", json);

        var loaded = _mods.Load(new HostMod());

        Assert.Empty(loaded.Refused);
        var log = Assert.Single(loaded.Logged(what));
        Assert.Equal(("things", "lamp", "bravo"), (log.Arg("point"), log.Arg("item"), log.Arg("mod")));
    }

    [Fact]
    public void Each_override_goes_to_the_log_with_the_fields_and_the_mods()
    {
        Thing("alpha", """{ "name": "Lamp", "price": 8, "size": { "width": 1 } }""");
        Thing("bravo", """{ "price": 6 }""");
        Thing("charlie", """{ "price": 5, "size": { "width": 2 }, "needs": "socket" }""");

        var log = _mods.Load(new HostMod()).Logged("override");

        Assert.Equal(
            [("bravo", "price", "alpha"), ("charlie", "price,size.width,needs", "bravo,alpha")],
            log.Select(m => (m.Arg("mod"), m.Arg("fields"), m.Arg("overridden"))));
        Assert.All(log, m => Assert.Equal(("things", "lamp"), (m.Arg("point"), m.Arg("item"))));
    }

    [Fact]
    public void An_item_given_in_code_is_replaced_by_a_file_that_is_whole()
    {
        Thing("alpha", """{ "name": "File", "price": 2 }""");

        var program = new HostMod { Registering = r => r.Add(HostMod.Things, "lamp", new Thing("Code", 1)) };
        var loaded = _mods.Load(program);

        Assert.Equal(new Thing("File", 2), loaded.Thing("lamp"));
        Assert.Single(loaded.Logged("override"));
    }

    [Theory]
    [InlineData("""{ "price": 2 }""", "ignored-item")]
    [InlineData("null", "code-item-kept")]
    public void A_file_over_code_starts_from_nothing_and_null_takes_no_code_item_out(string json, string what)
    {
        Thing("alpha", json);

        var program = new HostMod { Registering = r => r.Add(HostMod.Things, "lamp", new Thing("Code", 1)) };
        var loaded = _mods.Load(program);

        Assert.Empty(loaded.Refused);
        Assert.Equal(new Thing("Code", 1), loaded.Thing("lamp"));
        Assert.Single(loaded.Logged(what));
    }

    [Fact]
    public void Code_of_a_later_mod_replaces_an_item_of_files_whole()
    {
        _mods.Mod("delta", TestMods.Code("Delta"));
        _mods.CompileClass("delta", "Delta", "registry.Add(new ExtensionPoint<int>(\"numbers\"), \"a\", 7);");
        _mods.Write("alpha", "counts/a.json", "{ \"n\": 1 }");
        var numbers = new Contract.ExtensionPoint<int>("numbers");

        var loaded = _mods.Load(new HostMod { Registering = r => r.Open(numbers, "counts", new Count()) });

        Assert.Equal(7, Assert.Single(loaded.Items(numbers)).Item);
    }

    private sealed class Count : Contract.IItemReader<int>
    {
        public int Read(Contract.ItemFields item) => item.Integer("n");
    }
}
