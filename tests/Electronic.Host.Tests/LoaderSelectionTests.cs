using Electronic.Contract;
using Electronic.Host.Mods;

namespace Electronic.Host.Tests;

/// <summary>Loading some of the installed mods only, as a playthrough asks.</summary>
public sealed class LoaderSelectionTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    [Fact]
    public void Only_leaves_the_others_out_without_reporting_them()
    {
        _mods.ShippedMod("alpha");
        _mods.Mod("bravo");
        _mods.Mod("charlie");
        _mods.Write("delta", "mod.json", "not JSON");

        var loaded = ModLoader.Load(new(_mods.Shipped, _mods.Player) { Only = new HashSet<string> { "alpha", "charlie" } });

        Assert.Equal(["alpha", "charlie"], loaded.Ids());
        Assert.Empty(loaded.Refused);
    }

    [Fact]
    public void A_mod_taken_without_is_refused_with_its_reason_and_so_are_its_dependents()
    {
        _mods.Mod("alpha", TestMods.Code("alpha"));
        _mods.CompileClass("alpha", "alpha", register: """throw new InvalidOperationException("ran");""");
        _mods.Mod("bravo", TestMods.Deps("alpha"));
        _mods.Mod("charlie");
        var reason = new Message("test.threw");

        var loaded = ModLoader.Load(new(_mods.Shipped, _mods.Player)
        {
            Without = new Dictionary<string, Message> { ["alpha"] = reason },
        });

        Assert.Equal(["charlie"], loaded.Ids());
        Assert.Equal(reason, Assert.Single(loaded.Refused, mod => mod.Id == "alpha").Reason);
        Assert.Equal("alpha", loaded.Refusal("bravo", "dependencies").Reason.Arg("refused"));
    }
}
