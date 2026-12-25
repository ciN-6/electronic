namespace Electronic.Host.Tests;

/// <summary>What a mod calls its own assemblies never gets a shipped mod, nor an innocent one, refused.</summary>
public sealed class NameClaimTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    private void Shipped(string id, params string[] members) => _mods.ShippedMod(id, members);

    [Theory]
    [InlineData("System.Runtime")]
    [InlineData("Electronic.Simulation")]
    public void A_contract_named_like_an_assembly_of_the_program_refuses_its_mod_alone(string name)
    {
        _mods.Mod("alpha", TestMods.Code("Alpha"));
        _mods.CompileClass("alpha", "Alpha", members: "Type T => typeof(Electronic.Contract.IPart);");
        _mods.Mod("rogue", TestMods.Contract(name));
        _mods.Compile("rogue", name, "public class Claimed;");
        // Its private library bears the name too: a claim on it must not make it a copy.
        _mods.Mod("other");
        if (name != "System.Runtime")
            _mods.Compile("other", name, "public class Library;");

        var loaded = _mods.Load();

        Assert.Equal(["rogue"], loaded.RefusedIds());
        loaded.Refusal("rogue", "name-taken-by-program");
    }

    [Fact]
    public void A_contract_named_like_the_private_assembly_of_a_shipped_mod_is_the_one_refused()
    {
        Shipped("core", TestMods.Code("Core"));
        _mods.CompileClass("core", "Core");
        _mods.Mod("alpha", TestMods.Contract("Core"));
        _mods.Compile("alpha", "Core", "public class Claimed;");

        var loaded = _mods.Load();

        Assert.Equal(["core"], loaded.Ids());
        Assert.Equal("core", loaded.Refusal("alpha", "name-taken").Reason.Arg("other"));
    }

    [Fact]
    public void A_shipped_mod_is_never_refused_for_a_copy_of_what_a_player_mod_claims()
    {
        Shipped("core", TestMods.Code("Core"));
        var library = _mods.Compile("core", "Library", "public static class Tool;");
        _mods.CompileClass("core", "Core", register: "typeof(Tool).ToString();", references: library);
        _mods.Mod("alpha", TestMods.Contract("Library"));
        _mods.Compile("alpha", "Library", "public class Claimed;");

        Assert.Contains("core", _mods.Load().Ids());
    }

    [Fact]
    public void A_shipped_mod_is_never_refused_for_a_reference_to_what_a_player_mod_claims()
    {
        Shipped("core", TestMods.Code("Core"));
        var library = _mods.Compile("core", "Library", "public static class Tool;");
        _mods.CompileClass("core", "Core", members: "Type T => typeof(Tool);", references: library);
        File.Delete(library);
        _mods.Mod("alpha", TestMods.Contract("Library"));
        _mods.Compile("alpha", "Library", "public class Claimed;");

        // What it lacks is its own fault: no mod of the player has a say in it.
        _mods.Load().Refusal("core", "unknown-reference");
    }

    [Theory]
    [InlineData("alpha", "base")]
    [InlineData("zulu", "base")]
    public void A_mod_uses_the_contract_of_its_dependency_whoever_else_claims_the_name(string rogue, string owner)
    {
        const string shape = "namespace Shapes { public interface IShape; }";
        _mods.ShippedMod(owner, TestMods.Contract("Base.Contract"));
        var contract = _mods.Compile(owner, "Base.Contract", shape);
        _mods.Mod(rogue, TestMods.Contract("Base.Contract"));
        _mods.Compile(rogue, "Base.Contract", shape);
        _mods.Mod("child", TestMods.Code("Child"), TestMods.Deps(owner));
        _mods.CompileClass("child", "Child", members: "Type T => typeof(Shapes.IShape);", references: contract);

        var loaded = _mods.Load();

        Assert.Equal([rogue], loaded.RefusedIds());
        Assert.Equal(["base", "child"], loaded.Ids());
    }
}
