using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Logic;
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_part_added_is_placed_on_nothing_or_on_a_board(bool onBoard)
    {
        _mods.Mod("boards");
        _mods.Write("boards", "parts/board.json", """
            { "package": { "kind": "board" }, "price": 1, "holes": { "main": { "rows": ["a"], "columns": 2, "x": 0, "y": 0, "joined": "column" } } }
            """);
        var driver = new LogicDriver(Playthrough.From(Load("test-parts")));
        PlantedPin[] pins = [];
        if (onBoard)
        {
            driver.Send(n => TestParts.Place(n, "board"));
            pins = [new(1, 1, "a1"), new(2, 1, "a2")];
        }

        driver.Send(n => TestParts.Place(n, "test-beacon", new(0, 0), pins));

        var placed = driver.Slice().Build.Parts[^1];
        Assert.Equal("test-beacon", placed.PartId);
        Assert.Equal(pins, placed.Pins);
        Assert.All(driver.Events(), logicEvent => Assert.IsType<CommandDone>(logicEvent));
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
