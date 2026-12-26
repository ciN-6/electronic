using Electronic.App;
using Electronic.Contract;
using Electronic.Contract.Panels;
using Electronic.Host;
using Electronic.Host.Mods;
using Electronic.Tests;

namespace Electronic.Integration.Tests;

/// <summary>What the shipped mods give the program, through the points of the host.</summary>
public sealed class ShippedPartsTests : IDisposable
{
    private readonly TemporaryFolder _player = new("integration-");

    public void Dispose() => _player.Dispose();

    [Fact]
    public void Core_brings_its_nine_parts_and_their_names()
    {
        var mods = Load();

        var parts = mods.Items(HostPoints.Parts);
        Assert.Equal(["breadboard", "clock-module", "led-red", "power-module", "push-button", "resistor-1k", "resistor-220", "w65c02s", "wire"], parts.Select(part => part.Id).Order(StringComparer.Ordinal));
        Assert.All(parts, part => Assert.Contains(part.Item.NameKey, mods.Texts["en"].Keys));
        // The wire is its package; the others have a class, which draws them or makes their chip.
        Assert.All(parts, part => Assert.Equal(part.Id == "wire", part.Item.Part is null));
        Assert.Equal(830, parts.Single(part => part.Id == "breadboard").Item.Holes.Count);
        // Those with a chip make one, and their data says what it needs to run.
        Assert.All(parts, part =>
        {
            var chip = part.Item.Part?.CreateChip();
            Assert.Equal(part.Id is "clock-module" or "w65c02s", chip is not null);
            Assert.Equal(chip is not null, part.Item.Electrical.Power is not null);
        });
    }

    [Fact]
    public void Sandbox_brings_its_game_mode_which_allows_everything()
    {
        var mods = Load();

        Assert.Equal(["career", "sandbox"], mods.Items(HostPoints.GameModes).Select(each => each.Id));
        var mode = mods.Items(HostPoints.GameModes).Single(each => each.Id == "sandbox");
        Assert.Contains(mode.Item.NameKey, mods.Texts["en"].Keys);
        var rules = mode.Item.Class.Create();
        Assert.False(rules.Available.HasLimit);
        Assert.Null(rules.Exchange(new([new("led-red", PartData.StandardGradeId)], [])));
    }

    [Fact]
    public void A_mod_changes_the_price_of_the_led_of_core_and_nothing_else()
    {
        var before = Load().Items(HostPoints.Parts).ToDictionary(part => part.Id, part => part.Item);
        var folder = Directory.CreateDirectory(Path.Combine(_player.Path, "dear-leds", "parts")).Parent!.FullName;
        File.WriteAllText(Path.Combine(folder, "mod.json"), """
            { "id": "dear-leds", "name": "Dear LEDs", "version": "1.0.0", "host": "0.1.0", "loadAfter": ["core"] }
            """);
        File.WriteAllText(Path.Combine(folder, "parts", "led-red.json"), """{ "price": 2 }""");

        var mods = Load();

        Assert.Empty(mods.Refused);
        var after = mods.Items(HostPoints.Parts).ToDictionary(part => part.Id, part => part.Item);
        Assert.Equal(before.Keys.Order(StringComparer.Ordinal), after.Keys.Order(StringComparer.Ordinal));
        Assert.Equal([new("standard", 2m)], after["led-red"].Grades);
        foreach (var (id, part) in before)
        {
            var changed = after[id];
            Assert.Equal(part.Package, changed.Package);
            Assert.Equal(part.Pins, changed.Pins);
            Assert.Equal(part.Holes, changed.Holes);
            Assert.Equal(part.Part?.GetType().FullName, changed.Part?.GetType().FullName);
            if (id != "led-red")
                Assert.Equal(part.Grades.Select(Written), changed.Grades.Select(Written));
        }
    }

    [Fact]
    public void Two_mods_that_override_different_fields_of_a_part_of_core_both_take_effect()
    {
        var core = Load().Items(HostPoints.Parts).Single(part => part.Id == "clock-module").Item;
        foreach (var (mod, data) in new[] { ("dear-clock", """{ "grades": { "slow": { "price": 12 } } }"""), ("no-stock", """{ "equipment": false }""") })
        {
            var parts = Directory.CreateDirectory(Path.Combine(_player.Path, mod, "parts"));
            File.WriteAllText(Path.Combine(_player.Path, mod, "mod.json"), $$"""
                { "id": "{{mod}}", "name": "{{mod}}", "version": "1.0.0", "host": "0.2.0", "loadAfter": ["core"] }
                """);
            File.WriteAllText(Path.Combine(parts.FullName, "clock-module.json"), data);
        }

        var mods = Load();

        Assert.Empty(mods.Refused);
        var clock = mods.Items(HostPoints.Parts).Single(part => part.Id == "clock-module").Item;
        Assert.True(core.IsEquipment);
        Assert.False(clock.IsEquipment);
        Assert.Equal(12m, clock.FindGrade("slow")!.Price);
        Assert.Equal(core.FindGrade("fast")!.Price, clock.FindGrade("fast")!.Price);
    }

    // A grade's open positions are a dictionary, which a record compares by reference.
    private static string Written(GradeData grade) =>
        $"{grade.Id} {grade.Price} {string.Join(',', grade.OpenPositions.Select(open => $"{open.Key}={open.Value}").Order(StringComparer.Ordinal))}";

    private LoadedMods Load() => ModLoader.Load(new(Path.Combine(ProgramOutput.Folder, "mods"), _player.Path)
    {
        Program = new AppRegistration(),
        PanelsContract = typeof(IPanel).Assembly,
    });
}
