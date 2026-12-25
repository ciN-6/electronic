namespace Electronic.Host.Tests;

public sealed class LoadOrderTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    [Fact]
    public void Mods_load_after_their_dependencies_and_loadAfter_then_by_id()
    {
        _mods.Mod("delta");
        _mods.Mod("alpha", TestMods.Deps("charlie"));
        _mods.Mod("charlie", TestMods.After("delta", "nowhere"));
        _mods.ShippedMod("echo");
        _mods.Mod("bravo");

        Assert.Equal(["bravo", "delta", "charlie", "alpha", "echo"], _mods.Load().Ids());
    }

    [Fact]
    public void A_missing_refused_or_incompatible_dependency_refuses_the_mod_and_its_dependents_and_nothing_else()
    {
        _mods.Manifest("old", "1.0.0", "9.0.0");
        _mods.Mod("low");
        _mods.Mod("child", """ "dependencies": { "old": "1.0.0", "low": "1.5.0", "nowhere": "1.0.0" } """);
        _mods.Mod("grandchild", TestMods.Deps("child"));
        _mods.Mod("fine", TestMods.After("child"));

        var loaded = _mods.Load();

        Assert.Equal(["fine", "low"], loaded.Ids());
        Assert.Equal(["child", "grandchild", "old"], loaded.RefusedIds());
        var reason = loaded.Refusal("child", "dependencies").Reason;
        Assert.Equal(("nowhere", "old", "low"), (reason.Arg("missing"), reason.Arg("refused"), reason.Arg("incompatible")));
        Assert.Equal("child", loaded.Refusal("grandchild", "dependencies").Reason.Arg("refused"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mods_that_name_each_other_in_a_circle_are_refused_with_those_that_depend_on_them(bool byDependencies)
    {
        _mods.Mod("alpha", byDependencies ? TestMods.Deps("bravo") : TestMods.After("bravo"));
        _mods.Mod("bravo", TestMods.After("charlie"));
        _mods.Mod("charlie", TestMods.Deps("alpha"));
        _mods.Mod("child", TestMods.Deps("alpha"));
        _mods.Mod("later", TestMods.After("alpha"));
        _mods.Mod("self", TestMods.After("self"));
        _mods.Mod("zulu");

        var loaded = _mods.Load();

        Assert.Equal(["later", "zulu"], loaded.Ids());
        foreach (var id in new[] { "alpha", "bravo", "charlie" })
            Assert.Equal("alpha,bravo,charlie", loaded.Refusal(id, "circle").Reason.Arg("mods"));
        Assert.Equal("self", loaded.Refusal("self", "circle").Reason.Arg("mods"));
        loaded.Refusal("child", "dependencies");
    }

    [Fact]
    public void A_mod_refused_for_another_fault_does_not_make_a_circle()
    {
        _mods.Mod("alpha", TestMods.After("bravo"));
        _mods.Manifest("bravo", "1.0.0", "9.0.0", TestMods.After("alpha"));
        _mods.Mod("charlie", TestMods.After("delta"));
        _mods.Mod("delta", TestMods.After("charlie"), TestMods.Code("Nowhere"));

        var loaded = _mods.Load();

        Assert.Equal(["alpha", "charlie"], loaded.Ids());
        loaded.Refusal("delta", "missing-assembly");
    }
}
