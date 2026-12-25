using Electronic.Contract;
using Electronic.Host.Mods;

namespace Electronic.Host.Tests;

/// <summary>The test mods of parts, as the build installs them beside the tests: a part added, then its price changed.</summary>
public sealed class InstalledTestPartsTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    // Copied aside, without the mods of signs: loading them again would give their contract a second copy.
    private LoadedMods Load(params string[] ids)
    {
        foreach (var id in ids)
        {
            var source = Path.Combine(AppContext.BaseDirectory, "mods", id);
            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var copy = Path.Combine(_mods.Player, id, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy, overwrite: true);
            }
        }

        var loaded = _mods.Load(new HostRegistration());
        Assert.Empty(loaded.Refused);
        return loaded;
    }

    private static PartData Beacon(LoadedMods loaded) =>
        Assert.Single(loaded.Items(HostPoints.Parts), part => part.Id == "test-beacon").Item;

    [Fact]
    public void A_mod_adds_a_part_with_its_drawing_and_its_name()
    {
        var loaded = Load("test-parts");

        var beacon = Beacon(loaded);
        Assert.Equal(new ModulePackage(2), beacon.Package);
        Assert.Equal("TestParts.Beacon", beacon.Part?.GetType().FullName);
        Assert.Contains(beacon.NameKey, loaded.Texts["en"].Keys);
    }

    [Fact]
    public void Another_mod_changes_its_price_and_nothing_else()
    {
        var before = Beacon(Load("test-parts"));
        var after = Beacon(Load("test-cheap-parts"));

        Assert.Equal([new("standard", 2.50m)], before.Grades);
        Assert.Equal([new("standard", 1.00m)], after.Grades);
        Assert.Equal(before.Package, after.Package);
        Assert.Equal(before.Pins, after.Pins);
        Assert.Equal(before.Holes, after.Holes);
        Assert.Equal(before.Part?.GetType().FullName, after.Part?.GetType().FullName);
    }
}
