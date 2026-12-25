namespace Electronic.Host.Tests;

/// <summary>What a mod keeps of a reading, or of a fault, and uses later is its own fault: nothing gets out.</summary>
public sealed class LateRefusalTests : IDisposable
{
    private const string Numbers = "var numbers = new ExtensionPoint<int>(\"numbers\");";

    /// <summary>A reader that keeps what it is given, and a refusal it made while it ran.</summary>
    private const string Keeping = """
        static ItemFields fields; static ItemValue value; static Exception made;
        class R : IItemReader<int>
        {
            public int Read(ItemFields f)
            {
                fields = f;
                value = f.List("list")[0];
                made = f.Refuse("list", new Message("late"));
                return 0;
            }
        }
        """;

    private readonly TestMods _mods = new();

    public LateRefusalTests()
    {
        _mods.Mod("zulu");
    }

    public void Dispose() => _mods.Dispose();

    [Theory]
    [InlineData("throw made;", "ItemRefusal")]
    [InlineData("throw fields.Refuse(\"list\", new Message(\"late\"));", "InvalidOperationException")]
    [InlineData("throw value.Refuse(new Message(\"late\"));", "InvalidOperationException")]
    public void A_refusal_thrown_in_the_check_refuses_the_mod_that_throws_it(string check, string exception)
    {
        _mods.Mod("alpha", TestMods.Code("Alpha"));
        _mods.CompileClass(
            "alpha", "Alpha", Numbers + "registry.Open(numbers, \"counts\", new R());", check, Keeping);
        _mods.Write("alpha", "counts/a.json", "{ \"list\": [1] }");

        var loaded = _mods.Load();

        Assert.Equal(["zulu"], loaded.Ids());
        Assert.Equal(exception, loaded.Refusal("alpha", "exception").Reason.Arg("type"));
    }

    [Fact]
    public void A_refusal_thrown_by_another_reader_refuses_the_owner_of_that_reader()
    {
        _mods.Mod("alpha", TestMods.Code("Alpha"));
        _mods.CompileClass("alpha", "Alpha", """
            registry.Open(new ExtensionPoint<int>("numbers"), "counts", new R());
            registry.Open(new ExtensionPoint<int>("others"), "others", new S());
            """, members: Keeping + "class S : IItemReader<int> { public int Read(ItemFields f) => throw made; }");
        _mods.Write("alpha", "counts/a.json", "{ \"list\": [1] }");
        _mods.Write("alpha", "others/a.json", "{}");

        var loaded = _mods.Load();

        Assert.Equal(["zulu"], loaded.Ids());
        Assert.Equal("ItemRefusal", loaded.Refusal("alpha", "exception").Reason.Arg("type"));
    }

    // The fault of an earlier attempt names a mod that is no longer there.
    [Fact]
    public void A_fault_kept_from_an_earlier_attempt_refuses_the_mod_that_throws_it_again()
    {
        _mods.Mod("alpha", TestMods.Code("Alpha"));
        _mods.CompileClass("alpha", "Alpha", members: """
            public static Exception Kept;
            """, register: Numbers + """
            registry.Open(numbers);
            try { registry.Add(numbers, "Not an id", 1); }
            catch (Exception e) { AppDomain.CurrentDomain.SetData("kept", e); throw; }
            """);
        _mods.Mod("bravo", TestMods.Code("Bravo"));
        _mods.CompileClass("bravo", "Bravo", check: """
            if (AppDomain.CurrentDomain.GetData("kept") is Exception kept) throw kept;
            """);

        var loaded = _mods.Load();

        Assert.Equal(["zulu"], loaded.Ids());
        Assert.Equal("ModFault", loaded.Refusal("bravo", "exception").Reason.Arg("type"));
    }
}
