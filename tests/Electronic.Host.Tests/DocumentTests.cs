namespace Electronic.Host.Tests;

/// <summary>The Markdown texts of the mods, <c>lang/&lt;language&gt;/**/*.md</c>.</summary>
public sealed class DocumentTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    [Fact]
    public void Documents_are_kept_whole_by_their_path_without_suffix()
    {
        _mods.Mod("alpha");
        _mods.Write("alpha", "lang/en/techs/nop.md", "# Title\n\n  text  \n");
        _mods.Write("alpha", "lang/fr/intro.md", "bonjour");
        _mods.Write("alpha", "lang/en.json", """{ "key": "value" }""");

        var loaded = _mods.Load();

        Assert.Empty(loaded.Refused);
        Assert.Equal("# Title\n\n  text  \n", loaded.Documents["en"]["techs/nop"]);
        Assert.Equal("bonjour", loaded.Documents["fr"]["intro"]);
        Assert.Equal("value", loaded.Texts["en"]["key"]);
    }

    [Fact]
    public void The_last_mod_loaded_wins()
    {
        _mods.Mod("alpha");
        _mods.Write("alpha", "lang/en/a.md", "first");
        _mods.Mod("bravo", TestMods.After("alpha"));
        _mods.Write("bravo", "lang/en/a.md", "second");

        Assert.Equal("second", _mods.Load().Documents["en"]["a"]);
    }
}
