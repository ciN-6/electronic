namespace Electronic.Host.Tests;

public sealed class DiscoveryTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    [Fact]
    public void The_program_starts_with_no_mod_when_neither_folder_is_there()
    {
        var loaded = _mods.Load(new HostMod());

        Assert.Empty(loaded.Mods);
        Assert.Empty(loaded.Refused);
        Assert.Empty(loaded.ThingIds());
    }

    [Fact]
    public void Every_folder_of_both_folders_is_a_mod_unless_its_name_starts_with_a_dot()
    {
        _mods.ShippedMod("alpha");
        _mods.Mod("bravo");
        _mods.Mod(".git");
        _mods.Write("bravo", "../notes.txt", "a file, not a mod");

        var loaded = _mods.Load();

        Assert.Equal(["alpha", "bravo"], loaded.Ids());
        Assert.Equal([true, false], loaded.Mods.Select(mod => mod.Shipped));
        Assert.Equal(_mods.Folder("alpha"), loaded.Mods[0].Folder);
        Assert.Empty(loaded.Refused);
    }

    [Fact]
    public void A_folder_without_a_manifest_is_refused()
    {
        _mods.Write("empty", "readme.txt", "");

        var refused = _mods.Load().Refusal("empty", "no-manifest");

        Assert.Null(refused.Name);
        Assert.Equal(_mods.Folder("empty"), refused.Folder);
    }

    [Theory]
    [InlineData("0.1.0")]
    [InlineData("9.0.0")]
    public void A_player_mod_with_the_id_of_a_shipped_one_is_refused_even_if_that_one_is(string host)
    {
        _mods.ShippedMod("alpha");
        _mods.Manifest("alpha", "1.0.0", host);
        Directory.CreateDirectory(Path.Combine(_mods.Player, "alpha"));
        File.Copy(Path.Combine(_mods.Shipped, "alpha", "mod.json"), Path.Combine(_mods.Player, "alpha", "mod.json"));

        var loaded = _mods.Load();

        var refused = Assert.Single(loaded.Refused, mod => mod.Folder == Path.Combine(_mods.Player, "alpha"));
        Assert.Equal("mods.refused.shipped-id", refused.Reason.Key);
        Assert.Equal(host == "0.1.0" ? ["alpha"] : Array.Empty<string>(), loaded.Ids());
    }

    [Fact]
    public void Refused_mods_are_sorted_by_id()
    {
        _mods.ShippedMod("charlie", """ "loadafter": [] """);
        _mods.Write("delta", "x.txt", "");
        _mods.Mod("alpha", """ "loadafter": [] """);

        Assert.Equal(["alpha", "charlie", "delta"], _mods.Load().RefusedIds());
    }
}
