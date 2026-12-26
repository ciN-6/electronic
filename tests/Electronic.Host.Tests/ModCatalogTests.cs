using Electronic.Contract;
using Electronic.Host.Mods;

namespace Electronic.Host.Tests;

/// <summary>What is installed, told to the menu without running the code of any mod (ADR-0022).</summary>
public sealed class ModCatalogTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    [Fact]
    public void Everything_installed_is_listed_sorted_by_name()
    {
        _mods.ShippedMod("zulu");
        _mods.Mod("alpha", TestMods.Deps("zulu"));
        _mods.Write("broken", "mod.json", "not JSON");

        var catalog = Read();

        Assert.Equal(["broken", "alpha", "zulu"], catalog.Mods.Select(mod => mod.Id));
        var alpha = catalog.Mods[1];
        Assert.Equal(("Name of alpha", "1.0.0", false), (alpha.Name, alpha.Version, alpha.Shipped));
        Assert.Equal(["zulu"], alpha.Dependencies);
        Assert.Null(alpha.Refusal);
        Assert.True(catalog.Mods[2].Shipped);
        Assert.Equal("broken", catalog.Mods[0].Name);
        Assert.Equal("mods.refused.invalid-json", catalog.Mods[0].Refusal!.Key);
        Assert.Equal(Path.Combine(_mods.Folder("broken"), "mod.json"), catalog.Mods[0].File);
    }

    [Fact]
    public void No_code_of_a_mod_runs()
    {
        const string name = "Untouchable";
        _mods.Mod("alpha", TestMods.Code(name));
        _mods.Compile("alpha", name, """
            namespace Test
            {
                internal static class Start
                {
                    [System.Runtime.CompilerServices.ModuleInitializer]
                    internal static void Run() => throw new InvalidOperationException("initializer");
                }

                public sealed class Mod : IModClass
                {
                    static Mod() => throw new InvalidOperationException("static");
                    public Mod() => throw new InvalidOperationException("constructor");
                    public void Register(IModRegistry registry) => throw new InvalidOperationException("register");
                }
            }
            """);
        _mods.Write("alpha", "modes/free.json", """{ "class": "Test.Mod" }""");
        var ids = new HashSet<string> { "alpha" };

        var catalog = Read();

        Assert.Null(Assert.Single(catalog.Mods).Refusal);
        Assert.Equal("alpha", Assert.Single(catalog.Modes(ids)).Mod);
        Assert.Equal(["alpha"], catalog.Select(ids).Loading);
        Assert.DoesNotContain(AppDomain.CurrentDomain.GetAssemblies(), assembly => assembly.GetName().Name == name);
    }

    [Theory]
    [InlineData("modes/free.json", "[]", "bad-data-file")]
    [InlineData("modes/free.json", "{", "invalid-json")]
    [InlineData("modes/Free.json", "{}", "invalid-item-id")]
    [InlineData("lang/en.json", """{ "a": 1 }""", "bad-text-file")]
    public void A_file_the_loader_would_refuse_refuses_the_mod_and_its_dependents(string file, string content, string why)
    {
        _mods.Mod("alpha");
        var path = _mods.Write("alpha", file, content);
        _mods.Mod("bravo", TestMods.Deps("alpha"));

        var mods = Read().Mods;

        Assert.Equal(("mods.refused." + why, path), (mods[0].Refusal!.Key, mods[0].File));
        Assert.Equal("mods.refused.dependencies", mods[1].Refusal!.Key);
    }

    [Fact]
    public void Ticking_takes_the_dependencies_and_unticking_the_dependents()
    {
        _mods.Mod("alpha");
        _mods.Mod("bravo", TestMods.Deps("alpha"));
        _mods.Mod("charlie", TestMods.Deps("bravo", "gone"));
        _mods.Mod("delta");

        var catalog = Read();

        Assert.Equal(["alpha", "bravo", "charlie", "gone"], catalog.WithDependencies(["charlie"]).Order());
        Assert.Equal(["alpha", "bravo", "charlie"], catalog.WithDependents(["alpha"]).Order());
        Assert.Equal(["delta"], catalog.WithDependents(["delta"]));
    }

    [Fact]
    public void The_modes_are_those_of_the_mods_in_load_order_with_who_gives_the_class_and_the_last_name()
    {
        _mods.Mod("charlie");
        _mods.Write("charlie", "modes/career.json", """{ "class": "Test.Career" }""");
        _mods.Write("charlie", "modes/gone.json", """{ "class": "Test.Gone" }""");
        _mods.Write("charlie", "lang/en.json", """{ "mode.career": "Career", "mode.gone": "Gone" }""");
        _mods.Mod("alpha", TestMods.After("charlie"));
        _mods.Write("alpha", "modes/career.json", """{ "class": "Test.Harder" }""");
        _mods.Write("alpha", "modes/gone.json", "null");
        _mods.Write("alpha", "modes/nameless.json", """{ "class": "Test.Nameless" }""");
        _mods.Write("alpha", "modes/changed.json", "{ }");
        _mods.Mod("bravo", TestMods.After("alpha"));
        _mods.Write("bravo", "lang/en.json", """{ "mode.career": "Hard career" }""");
        _mods.Mod("delta");
        _mods.Write("delta", "modes/other.json", """{ "class": "Test.Other" }""");

        var modes = Read().Modes(new HashSet<string> { "alpha", "bravo", "charlie" });

        Assert.Equal([new("career", "alpha", "Hard career"), new CatalogMode("nameless", "alpha", null)], modes);
    }

    [Fact]
    public void A_selection_says_what_will_load_and_why_the_rest_will_not()
    {
        _mods.Mod("alpha");
        _mods.Mod("bravo", TestMods.Deps("alpha"));
        _mods.Manifest("charlie", "1.0.0", "9.0.0");
        _mods.Mod("delta", TestMods.Deps("charlie"));
        _mods.Mod("echo");

        var selection = Read().Select(new HashSet<string> { "bravo", "delta", "gone" });

        Assert.Equal(["alpha", "bravo"], selection.Loading);
        Assert.Equal(["charlie", "delta", "gone"], selection.Out.Keys.Order());
        Assert.Equal("mods.refused.host-version", selection.Out["charlie"]!.Key);
        Assert.Equal("mods.refused.dependencies", selection.Out["delta"]!.Key);
        Assert.Null(selection.Out["gone"]);
    }

    [Fact]
    public void A_selection_owes_nothing_to_the_mods_left_out_of_it()
    {
        _mods.ShippedMod("alpha", TestMods.Code("same"));
        _mods.Compile("alpha", "same", "public sealed class A { }");
        _mods.Mod("bravo", TestMods.Code("same"));
        _mods.Compile("bravo", "same", "public sealed class B { }");
        var catalog = Read();

        Assert.Equal(["bravo"], catalog.Select(new HashSet<string> { "bravo" }).Loading);
    }

    [Fact]
    public void Mods_that_clash_only_with_each_other_are_not_refused()
    {
        _mods.ShippedMod("alpha", TestMods.Code("same"));
        _mods.Compile("alpha", "same", "public sealed class A { }");
        _mods.Mod("bravo", TestMods.Code("same"));
        _mods.Compile("bravo", "same", "public sealed class B { }");
        _mods.Mod("charlie", TestMods.After("delta"));
        _mods.Mod("delta", TestMods.After("charlie"));

        Assert.All(Read().Mods, mod => Assert.Null(mod.Refusal));
    }

    [Fact]
    public void A_mod_that_clashes_with_what_it_depends_on_is_refused()
    {
        _mods.Mod("alpha", TestMods.After("bravo"));
        _mods.Mod("bravo", TestMods.Deps("alpha"));

        var mods = Read().Mods;

        Assert.Equal("mods.refused.circle", mods.Single(mod => mod.Id == "bravo").Refusal!.Key);
        Assert.Null(mods.Single(mod => mod.Id == "alpha").Refusal);
    }

    private ModCatalog Read() => ModCatalog.Read(new(_mods.Shipped, _mods.Player));
}
