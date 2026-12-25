namespace Electronic.Host.Tests;

public sealed class TextTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    [Fact]
    public void Texts_are_merged_by_key_in_load_order_and_null_takes_a_key_out()
    {
        _mods.Mod("alpha");
        _mods.Write("alpha", "lang/en.json", """{ "a": "A", "b": "B", "c": "C" }""");
        _mods.Write("alpha", "lang/fr.json", """{ "a": "Un" }""");
        _mods.Mod("bravo");
        _mods.Write("bravo", "lang/en.json", """{ "b": "Bee", "c": null }""");

        var texts = _mods.Load().Texts;

        Assert.Equal(["en", "fr"], texts.Keys.Order());
        Assert.Equal(new Dictionary<string, string> { ["a"] = "A", ["b"] = "Bee" }, texts["en"]);
        Assert.Equal("Un", texts["fr"]["a"]);
    }

    [Theory]
    [InlineData("""{ "a": 1 }""")]
    [InlineData("""{ "a": { "b": "c" } }""")]
    [InlineData("null")]
    [InlineData("""["a"]""")]
    public void Anything_else_in_a_text_file_refuses_the_mod(string content)
    {
        _mods.Mod("alpha");
        _mods.Write("alpha", "lang/de.json", """{ "kept": "no" }""");
        var path = _mods.Write("alpha", "lang/en.json", content);

        var loaded = _mods.Load();

        Assert.Equal(path, loaded.Refusal("alpha", "bad-text-file").File);
        Assert.Empty(loaded.Texts);
    }
}
