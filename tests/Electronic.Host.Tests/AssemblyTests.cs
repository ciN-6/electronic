using System.Runtime.Loader;
using Electronic.Contract;

namespace Electronic.Host.Tests;

/// <summary>What the assemblies of a mod ship and reference, checked before any is loaded.</summary>
public sealed class AssemblyTests : IDisposable
{
    private const string Shape = "namespace Shapes { public interface IShape; }";
    private const string UsesShape = "public sealed class Square : Shapes.IShape;";

    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    /// <summary>The mod <c>base</c>, with its contract and its private assembly.</summary>
    private (string Contract, string Private) Base()
    {
        _mods.Mod("base", TestMods.Contract("Base.Contract"), TestMods.Code("Base"));
        var contract = _mods.Compile("base", "Base.Contract", Shape);
        return (contract, _mods.CompileClass("base", "Base"));
    }

    private void Child(string source, string[] references, params string[] members)
    {
        _mods.Mod("child", [TestMods.Code("Child"), .. members]);
        _mods.CompileClass("child", "Child", members: source, references: references);
    }

    [Fact]
    public void A_mod_that_uses_the_contract_of_a_dependency_loads()
    {
        var (contract, _) = Base();
        Child(UsesShape, [contract], TestMods.Deps("base"));

        var loaded = _mods.Load();

        Assert.Empty(loaded.Refused);
        Assert.Equal(["base", "child"], loaded.Ids());
    }

    [Theory]
    [InlineData("Electronic.Contract")]
    [InlineData("Electronic.Contract.Panels")]
    [InlineData("Avalonia")]
    [InlineData("Avalonia.Base")]
    [InlineData("base.contract")]
    public void A_copy_of_a_contract_or_of_Avalonia_refuses_the_mod_and_names_the_file(string name)
    {
        Base();
        _mods.Mod("child");
        var copy = _mods.Compile("child", name, "public class Copy;");

        var refused = _mods.Load().Refusal("child", "copy");

        Assert.Equal(copy, refused.File);
        Assert.Equal(name, refused.Reason.Arg("assembly"));
    }

    [Fact]
    public void A_native_library_is_left_alone()
    {
        _mods.Mod("alpha");
        _mods.Write("alpha", "native.dll", "MZ, but not an assembly");

        Assert.Equal(["alpha"], _mods.Load().Ids());
    }

    [Theory]
    [InlineData("Electronic.Host", "private")]
    [InlineData("electronic.simulation", "contract")]
    [InlineData("System.Text.Json", "private")]
    public void A_name_the_program_has_refuses_the_mod(string name, string which)
    {
        _mods.Mod("alpha", which == "private" ? TestMods.Code(name) : TestMods.Contract(name));
        _mods.CompileClass("alpha", name);

        Assert.Equal(name, _mods.Load().Refusal("alpha", "name-taken-by-program").Reason.Arg("assembly"));
    }

    [Theory]
    [InlineData("private", false)]
    [InlineData("private", true)]
    [InlineData("contract", false)]
    public void A_name_another_mod_has_goes_to_the_shipped_mod_then_to_the_first_loaded(string which, bool secondIsShipped)
    {
        foreach (var (id, name) in new[] { ("alpha", "Same"), ("bravo", "SAME") })
        {
            var member = which == "private" ? TestMods.Code(name) : TestMods.Contract(name);
            if (id == "bravo" && secondIsShipped)
                _mods.ShippedMod(id, member);
            else
                _mods.Mod(id, member);
            _mods.CompileClass(id, name);
        }

        var loaded = _mods.Load();

        var (winner, loser) = secondIsShipped ? ("bravo", "alpha") : ("alpha", "bravo");
        Assert.Equal([winner], loaded.Ids());
        Assert.Equal(winner, loaded.Refusal(loser, "name-taken").Reason.Arg("other"));
    }

    [Fact]
    public void Two_mods_may_ship_the_same_private_library()
    {
        foreach (var id in new[] { "alpha", "bravo" })
        {
            _mods.Mod(id, TestMods.Code(id));
            var library = _mods.Compile(id, "Library", "public static class Tool;");
            _mods.CompileClass(id, id, register: "typeof(Tool).ToString();", references: library);
        }

        Assert.Equal(["alpha", "bravo"], _mods.Load().Ids());
    }

    [Fact]
    public void A_library_is_found_by_its_name_whatever_its_file_is_called()
    {
        _mods.Mod("alpha", TestMods.Code("Alpha"));
        var library = _mods.Compile("alpha", "Library", "public static class Tool;");
        _mods.CompileClass("alpha", "Alpha", register: "typeof(Tool).ToString();", references: library);
        File.Move(library, Path.Combine(_mods.Folder("alpha"), "renamed.dll"));

        Assert.Equal(["alpha"], _mods.Load().Ids());
    }

    [Fact]
    public void A_mod_that_references_the_private_assembly_of_another_is_refused()
    {
        var (_, secret) = Base();
        _mods.Mod("child", TestMods.Code("Child"), TestMods.Deps("base"));
        _mods.Compile("child", "Child", "public class Thief { Test.Mod M; }", secret);

        var reason = _mods.Load().Refusal("child", "private-reference").Reason;

        Assert.Equal(("Base", "base"), (reason.Arg("assembly"), reason.Arg("other")));
    }

    [Fact]
    public void A_contract_used_without_naming_its_mod_in_dependencies_refuses_the_mod()
    {
        var (contract, _) = Base();
        Child(UsesShape, [contract], TestMods.After("base"));

        var reason = _mods.Load().Refusal("child", "undeclared-contract").Reason;

        Assert.Equal(("Base.Contract", "base"), (reason.Arg("assembly"), reason.Arg("other")));
    }

    [Fact]
    public void A_reference_to_an_assembly_of_the_program_refuses_the_mod()
    {
        Child("Type T => typeof(Electronic.Host.Mods.ModLoader);", [typeof(Host.Mods.ModLoader).Assembly.Location]);

        Assert.Equal("Electronic.Host", _mods.Load().Refusal("child", "program-reference").Reason.Arg("assembly"));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void The_panels_contract_is_used_only_with_panels_in_the_manifest(bool declared, bool accepted)
    {
        var panels = typeof(Contract.Panels.IPanel).Assembly.Location;
        Child("public static class P { public static Type T => typeof(Electronic.Contract.Panels.IPanel); }", [panels], declared ? ["\"panels\": \"0.1.0\""] : []);

        var loaded = _mods.Load(panels: true);

        if (accepted)
            Assert.Equal(["child"], loaded.Ids());
        else
            loaded.Refusal("child", "panels-undeclared");
    }

    [Fact]
    public void A_reference_to_an_assembly_nobody_has_refuses_the_mod()
    {
        _mods.Mod("child", TestMods.Code("Child"));
        var library = _mods.Compile("child", "Library", "public static class Tool;");
        _mods.CompileClass("child", "Child", register: "typeof(Tool).ToString();", references: library);
        File.Delete(library);

        Assert.Equal("Library", _mods.Load().Refusal("child", "unknown-reference").Reason.Arg("assembly"));
    }

    [Theory]
    [InlineData(null, "missing-assembly")]
    [InlineData("not an assembly", "not-an-assembly")]
    public void A_file_the_manifest_names_that_is_not_there_or_not_an_assembly_refuses_the_mod(string? content, string why)
    {
        _mods.Mod("alpha", TestMods.Contract("Alpha.Contract"));
        if (content is not null)
            _mods.Write("alpha", "Alpha.Contract.dll", content);

        Assert.Equal("Alpha.Contract.dll", _mods.Load().Refusal("alpha", why).Reason.Arg("file"));
    }

    [Fact]
    public void A_contract_assembly_is_loaded_once_whatever_the_number_of_mods_that_use_it()
    {
        var (contract, _) = Base();
        foreach (var id in new[] { "one", "two", "three" })
        {
            _mods.Mod(id, TestMods.Deps("base"), TestMods.Code(id));
            _mods.CompileClass(id, id, register: "typeof(Shapes.IShape).ToString();", references: contract);
        }

        // The last mod is refused: loading starts again and must not load the contract a second time.
        _mods.Mod("zulu", TestMods.Code("Zulu"));
        _mods.CompileClass("zulu", "Zulu", register: "throw new Exception();");

        var loaded = _mods.Load();

        Assert.Equal(["base", "one", "three", "two"], loaded.Ids());
        Assert.Single(
            AssemblyLoadContext.All.SelectMany(context => context.Assemblies),
            assembly => !assembly.IsDynamic && assembly.Location == contract);
    }
}
