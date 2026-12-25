using Electronic.Contract;

namespace Electronic.Host.Tests;

/// <summary>What a reader may ask of the data of an item.</summary>
public sealed class ItemFieldsTests : IDisposable
{
    private static readonly ExtensionPoint<string> Words = new("words");

    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    private string Read(string json, Func<ItemFields, string> read)
    {
        _mods.Mod("alpha");
        _mods.Write("alpha", "words/a.json", json);
        var loaded = _mods.Load(new HostMod { Registering = r => r.Open(Words, "words", new Reader(read)) });

        Assert.Empty(loaded.Refused);
        return Assert.Single(loaded.Items(Words)).Item;
    }

    [Fact]
    public void Every_getter_gives_the_value_of_its_kind_and_an_optional_one_null_when_absent()
    {
        var read = Read(
            """{ "d": 1.5, "f": true, "m": 2.50, "o": {}, "g": { "x": {} }, "l": [ 1, 2.5, false, {}, [] ] }""",
            item => string.Join(' ',
            [
                item.Id, $"{item.Number("d") * 2}", $"{item.Flag("f")}", $"{item.Decimal("m") * 2 == 5}",
                $"{item.Object("o").Id}{item.Objects("g")[0].Key}", $"{item.List("l")[0].Integer()}",
                $"{item.List("l")[1].Number() * 2}", $"{item.List("l")[2].Flag()}",
                string.Join(',', item.List("l").Select(value => value.Kind)),
                $"[{item.OptionalText("no")}{item.OptionalInteger("no")}{item.OptionalNumber("no")}{item.OptionalDecimal("no")}"
                    + $"{item.OptionalFlag("no")}{item.OptionalObject("no")}{item.OptionalObjects("no")}{item.OptionalList("no")}]",
            ]));

        Assert.Equal("a 3 True True ax 1 5 False Number,Number,Flag,Object,List []", read);
    }

    [Fact]
    public void The_fields_are_only_usable_while_the_reader_runs()
    {
        ItemFields? kept = null;

        Read("{}", item =>
        {
            kept = item;
            return "";
        });

        Assert.Throws<InvalidOperationException>(() => kept!.OptionalText("late"));
    }

    [Theory]
    [InlineData("""{ "a": "\ud800" }""")]
    [InlineData("""{ "\ud800": 1 }""")]
    public void A_text_that_is_not_Unicode_refuses_the_mod_in_any_file(string json)
    {
        foreach (var (mod, file) in new[] { ("data", "things/a.json"), ("texts", "lang/en.json"), ("manifest", "mod.json") })
        {
            _mods.Mod(mod);
            _mods.Write(mod, file, json);
        }

        var loaded = _mods.Load(new HostMod());

        Assert.Equal(["data", "manifest", "texts"], loaded.RefusedIds());
        Assert.All(loaded.Refused, refused => Assert.Equal("mods.refused.invalid-json", refused.Reason.Key));
    }

    private sealed class Reader(Func<ItemFields, string> read) : IItemReader<string>
    {
        public string Read(ItemFields item) => read(item);
    }
}
