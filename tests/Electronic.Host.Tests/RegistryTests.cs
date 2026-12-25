using Electronic.Contract;

namespace Electronic.Host.Tests;

public sealed class RegistryTests : IDisposable
{
    private const string Numbers = "var p = new ExtensionPoint<int>(\"numbers\");";

    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    private void CodeMod(string id, string register)
    {
        _mods.Mod(id, TestMods.Code(id));
        _mods.CompileClass(id, id, register,
            members: "class R : IItemReader<int> { public int Read(ItemFields f) => f.Integer(\"n\"); }");
    }

    [Fact]
    public void Items_given_in_code_are_read_in_the_order_first_given_and_the_last_one_wins()
    {
        CodeMod("alpha", Numbers + " registry.Open(p); registry.Add(p, \"two\", 2); registry.Add(p, \"one\", 1);");
        CodeMod("bravo", Numbers + " registry.Add(p, \"three\", 3); registry.Add(p, \"two\", 22);");

        var loaded = _mods.Load();

        Assert.Equal(
            [new("two", 22), new("one", 1), new("three", 3)],
            loaded.Items(new ExtensionPoint<int>("numbers")));
        var log = Assert.Single(loaded.Logged("override"));
        Assert.Equal(("numbers", "two", "bravo", "alpha"), (log.Arg("point"), log.Arg("item"), log.Arg("mod"), log.Arg("overridden")));
    }

    [Theory]
    [InlineData("var q = new ExtensionPoint<int>(\"numbers\"); registry.Open(q);", "point-taken")]
    [InlineData("var q = new ExtensionPoint<int>(\"others\"); registry.Open(q, \"counts\", new R());", "folder-taken")]
    public void A_point_or_a_folder_already_open_refuses_the_second_mod_and_names_both(string register, string why)
    {
        CodeMod("alpha", Numbers + " registry.Open(p, \"counts\", new R());");
        CodeMod("bravo", register);

        var loaded = _mods.Load();

        Assert.Equal(["alpha"], loaded.Ids());
        var reason = loaded.Refusal("bravo", why).Reason;
        Assert.Equal("alpha", reason.Arg("other"));
    }

    [Theory]
    [InlineData("registry.Open(p, \"lang\", new R());", "invalid-folder")]
    [InlineData("registry.Open(p, \"a/b\", new R());", "invalid-folder")]
    [InlineData("registry.Add(p, \"a\", 1);", "point-not-open")]
    [InlineData("registry.Open(p); registry.Add(new ExtensionPoint<long>(\"numbers\"), \"a\", 1L);", "point-type")]
    [InlineData("registry.Open(p); registry.Add(p, \"A b\", 1);", "invalid-item-id")]
    [InlineData("registry.Open(p); registry.Add(p, \"a\", 1); registry.Add(p, \"a\", 2);", "duplicate-item")]
    [InlineData("try { registry.Add(p, \"a\", 1); } catch { }", "point-not-open")]
    public void A_wrong_registration_refuses_the_mod(string register, string why)
    {
        CodeMod("alpha", Numbers + " " + register);

        _mods.Load().Refusal("alpha", why);
    }

    [Theory]
    [InlineData("things/a.json", "things/a.extra.json")]
    [InlineData("things/a.json", null)]
    public void The_same_item_twice_in_one_mod_refuses_it(string first, string? second)
    {
        _mods.Mod("alpha", TestMods.Code("Alpha"));
        var added = second is null ? "registry.Add(p, \"a\", 1);" : "";
        _mods.CompileClass("alpha", "Alpha",
            "var p = new ExtensionPoint<int>(\"numbers\"); registry.Open(p, \"things\", new R()); " + added,
            members: "class R : IItemReader<int> { public int Read(ItemFields f) => 0; }");
        _mods.Write("alpha", first, "{}");
        if (second is not null)
            _mods.Write("alpha", second, "{}");

        Assert.Equal("a", _mods.Load().Refusal("alpha", "duplicate-item").Reason.Arg("item"));
    }

    [Theory]
    [InlineData("things/Big.json", "{}", "invalid-item-id")]
    [InlineData("things/a.json", "[1]", "bad-data-file")]
    [InlineData("things/a.json", "{ \"name\": ", "invalid-json")]
    [InlineData("things/a.json", "{ \"name\": \"a\", \"name\": \"b\" }", "invalid-json")]
    public void A_bad_data_file_refuses_the_mod_whole_and_what_it_registered_is_gone(string file, string content, string why)
    {
        _mods.Mod("alpha");
        _mods.Write("alpha", "things/good.json", """{ "name": "A", "price": 1 }""");
        var path = _mods.Write("alpha", file, content);

        var loaded = _mods.Load(new HostMod());

        Assert.Equal(path, loaded.Refusal("alpha", why).File);
        Assert.Empty(loaded.ThingIds());
    }

    [Fact]
    public void A_folder_nobody_opened_before_the_mod_is_ignored_and_logged()
    {
        _mods.Mod("alpha");
        _mods.Write("alpha", "counts/a.json", "{ \"n\": 1 }");
        _mods.Write("alpha", "lang/en.json", "{}");
        _mods.Write("alpha", ".hidden/a.json", "{}");
        CodeMod("bravo", Numbers + " registry.Open(p, \"counts\", new R());");
        _mods.Write("bravo", "counts/b.json", "{ \"n\": 2 }");

        var loaded = _mods.Load();

        Assert.Equal(["b"], loaded.Items(new ExtensionPoint<int>("numbers")).Select(item => item.Id));
        var log = Assert.Single(loaded.Logged("ignored-folder"));
        Assert.Equal(("alpha", "counts"), (log.Arg("mod"), log.Arg("folder")));
    }

    [Fact]
    public void Sub_folders_and_other_files_of_an_opened_folder_are_ignored_and_logged()
    {
        _mods.Mod("alpha");
        _mods.Write("alpha", "things/notes.txt", "");
        _mods.Write("alpha", "things/more/a.json", "{}");
        _mods.Write("alpha", "things/.DS_Store", "");

        var loaded = _mods.Load(new HostMod());

        Assert.Equal(["things/more", "things/notes.txt"], loaded.Logged("ignored-file").Select(m => m.Arg("file")));
        Assert.Empty(loaded.ThingIds());
    }

    [Fact]
    public void The_registry_and_the_items_throw_once_their_pass_is_over()
    {
        IModRegistry? registry = null;
        IModItems? items = null;

        _mods.Load(new HostMod { Registering = r => registry = r, Checking = i => items = i });

        Assert.Throws<InvalidOperationException>(() => registry!.Add(HostMod.Things, "a", new Thing("a", 1)));
        Assert.Throws<InvalidOperationException>(() => registry!.Open(new ExtensionPoint<int>("late")));
        Assert.Throws<InvalidOperationException>(() => items!.Items(HostMod.Things));
    }
}
