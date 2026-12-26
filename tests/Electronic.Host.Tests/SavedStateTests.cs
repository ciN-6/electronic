using Electronic.Contract;

namespace Electronic.Host.Tests;

/// <summary>One saved state for each mod, known by the id of the mod.</summary>
public sealed class SavedStateTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    [Fact]
    public void A_mod_gives_its_state_under_its_own_id()
    {
        StateMod("alpha", "alpha");

        var loaded = _mods.Load(new HostRegistration());

        Assert.Empty(loaded.Refused);
        Assert.Equal("alpha", Assert.Single(loaded.Items(HostPoints.SavedStates)).Id);
    }

    [Theory]
    [InlineData("other")]
    [InlineData("alpha")]
    public void A_state_under_another_id_refuses_the_mod_that_gave_it(string id)
    {
        StateMod("alpha", "alpha");
        StateMod("bravo", id);

        var loaded = _mods.Load(new HostRegistration());

        Assert.Equal(["alpha"], loaded.Ids());
        Assert.Equal(id, loaded.Refusal("bravo", "saved-state-id").Reason.Arg("item"));
        Assert.Equal("alpha", Assert.Single(loaded.Items(HostPoints.SavedStates)).Id);
    }

    private void StateMod(string mod, string id)
    {
        _mods.Mod(mod, TestMods.Code(mod));
        _mods.CompileClass(mod, mod, register: $"""registry.Add(HostPoints.SavedStates, "{id}", new SavedStateData(_ => null));""");
    }
}
