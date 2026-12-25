namespace Electronic.Host.Tests;

/// <summary>The class of a mod: made, called, and refused when it fails.</summary>
public sealed class ModClassTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    [Theory]
    [InlineData("public class Other;", "class-absent")]
    [InlineData("namespace Test { public class Mod; }", "not-mod-class")]
    [InlineData("namespace Test { public abstract class Mod : IModClass { public void Register(IModRegistry r) { } } }", "class-not-made")]
    [InlineData("namespace Test { public class Mod : IModClass { public Mod(int x) { } public void Register(IModRegistry r) { } } }", "class-not-made")]
    public void A_class_that_cannot_be_used_refuses_the_mod(string source, string why)
    {
        _mods.Mod("alpha", TestMods.Code("Alpha"));
        _mods.Compile("alpha", "Alpha", source);

        Assert.Equal("Test.Mod", _mods.Load().Refusal("alpha", why).Reason.Arg("class"));
    }

    [Theory]
    [InlineData("static Mod() => throw new InvalidOperationException(\"boom\");", "", "")]
    [InlineData("public Mod() => throw new InvalidOperationException(\"boom\");", "", "")]
    [InlineData("", "throw new InvalidOperationException(\"boom\");", "")]
    [InlineData("", "", "throw new InvalidOperationException(\"boom\");")]
    public void Any_exception_from_the_code_of_a_mod_refuses_it(string members, string register, string check)
    {
        _mods.Mod("alpha", TestMods.Code("Alpha"));
        _mods.CompileClass("alpha", "Alpha", register, check, members);
        _mods.Mod("child", TestMods.Deps("alpha"));
        _mods.Mod("zulu");

        var loaded = _mods.Load();

        Assert.Equal(["zulu"], loaded.Ids());
        var reason = loaded.Refusal("alpha", "exception").Reason;
        Assert.Equal(("InvalidOperationException", "boom"), (reason.Arg("type"), reason.Arg("message")));
    }

    [Fact]
    public void Loading_starts_again_with_new_instances_and_nothing_loaded_twice()
    {
        _mods.Mod("alpha", TestMods.Code("Alpha"));
        _mods.CompileClass(
            "alpha", "Alpha",
            members: "static int made; int calls; public Mod() => made++;",
            register: """
                if (++calls > 1) throw new Exception();
                var things = new ExtensionPoint<int>("numbers");
                registry.Open(things);
                registry.Add(things, "made", made);
                """);
        _mods.Write("alpha", "extra/x.json", "{}");
        _mods.Mod("bravo", TestMods.Code("Bravo"));
        _mods.CompileClass("bravo", "Bravo", check: "throw new Exception();");

        var loaded = _mods.Load();

        Assert.Equal(["alpha"], loaded.Ids());
        Assert.Equal(2, Assert.Single(loaded.Items(new Contract.ExtensionPoint<int>("numbers"))).Item);
        Assert.Single(loaded.Logged("ignored-folder"));
    }

    [Fact]
    public void A_fault_of_the_program_own_class_is_not_hidden()
    {
        var program = new HostMod { Registering = _ => throw new NotSupportedException("ours") };

        Assert.Throws<NotSupportedException>(() => _mods.Load(program));
    }

    [Fact]
    public void A_fault_of_the_program_own_check_is_not_hidden()
    {
        var program = new HostMod { Checking = _ => throw new NotSupportedException("ours") };

        Assert.Throws<NotSupportedException>(() => _mods.Load(program));
    }

    [Fact]
    public void A_fault_of_the_program_own_reader_is_not_hidden()
    {
        _mods.Mod("alpha");
        _mods.Write("alpha", "boxes/a.json", "{}");
        var program = new HostMod
        {
            Registering = registry => registry.Open(new Contract.ExtensionPoint<int>("boxes"), "boxes", new Failing()),
        };

        Assert.Throws<NotSupportedException>(() => _mods.Load(program));
    }

    private sealed class Failing : Contract.IItemReader<int>
    {
        public int Read(Contract.ItemFields item) => throw new NotSupportedException("ours");
    }
}
