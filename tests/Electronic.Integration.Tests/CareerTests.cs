using Electronic.App;
using Electronic.Contract;
using Electronic.Contract.Panels;
using Electronic.Host;
using Electronic.Host.Logic;
using Electronic.Host.Mods;
using Electronic.Host.Saves;
using Electronic.Tests;

namespace Electronic.Integration.Tests;

/// <summary>The Career of the shipped <c>core</c>, through the loader, and what other mods do to it.</summary>
public sealed class CareerTests : IDisposable
{
    private const int Frequency = 0, TenHertz = 3;

    // The grade of the clock module the trial tech sells.
    private static readonly PartCopy SlowClock = new("clock-module", "slow");

    private readonly TemporaryFolder _player = new("integration-");

    public void Dispose() => _player.Dispose();

    [Fact]
    public void The_trial_tech_pays_the_whole_build_with_35_wires_and_a_few_spare_LEDs()
    {
        var mods = Load();
        var prices = mods.Items(HostPoints.Parts).ToDictionary(part => part.Id, part => part.Item);
        var build = NopBuild.Parts(SlowClock).Sum(step => prices[step.Copy.PartId].FindGrade(step.Copy.Grade)!.Price)
            + 35 * prices["wire"].Grades[0].Price;

        var (_, career) = Started(mods, "career");

        Assert.All(["tech.hard-wired-nop", "mode.career"], key => Assert.Contains(key, mods.Texts["en"].Keys));
        Assert.Equal(["hard-wired-nop"], career.UnlockedTechs);
        Assert.InRange(career.Money - build, 3 * prices["led-red"].Grades[0].Price, 1m);
        Assert.Equal(
            NopBuild.Parts(SlowClock).Select(step => step.Copy).Append(new("wire", "standard")).Distinct()
                .OrderBy(copy => copy.PartId, StringComparer.Ordinal),
            career.Offers.Select(offer => offer.Copy));
    }

    [Theory]
    [InlineData("career")]
    [InlineData("sandbox")]
    [InlineData("stock")]
    [InlineData(null)]
    public void The_same_build_counts_in_every_game_mode(string? mode)
    {
        var mods = Load(Path.Combine(AppContext.BaseDirectory, "mods"));
        var (playthrough, _) = Started(mods, mode);
        var run = new NopRun(playthrough, SlowClock);
        if (mode == "career")
        {
            var copies = NopBuild.Parts(SlowClock).Select(step => step.Copy)
                .Concat(NopBuild.Wires().Select(_ => new PartCopy("wire", "standard")));
            foreach (var bought in copies.GroupBy(copy => copy))
                run.Do(new ModCommand(1, CoreTypes.BuyPart(playthrough, bought.Key.PartId, bought.Key.Grade, bought.Count())));
        }

        run.Place(SlowClock);
        run.Set("clock", Frequency, TenHertz);
        run.Switch(on: true);
        var shown = new List<int>();
        for (var look = 0; look < 150; look++)
        {
            run.Advance(TimeSpan.FromMilliseconds(20));
            var count = run.Count();
            if (shown.Count == 0 || shown[^1] != count)
                shown.Add(count);
        }

        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, 0], shown.SkipWhile(count => count != 0).Take(9));
        Assert.DoesNotContain(run.Events(), each => each is not CommandDone);
        if (mode == "career")
            Assert.Empty(CoreTypes.Career(run.Look(), playthrough).Inventory);
    }

    [Fact]
    public void A_copy_the_inventory_lacks_is_refused_and_the_build_and_the_inventory_stay()
    {
        var (playthrough, _) = Started(Load(), "career");
        var run = new NopRun(playthrough, SlowClock);
        run.Do(new ModCommand(1, CoreTypes.BuyPart(playthrough, "breadboard", "standard", 1)));
        run.Do(new PlacePart(2, new("breadboard", "standard"), NopBuild.BoardAt, []));
        var before = run.Look();
        run.Events();

        run.Do(new PlacePart(3, new("breadboard", "standard"), new(9000, 1800), []));

        var refused = Assert.IsType<CommandRefused>(Assert.Single(run.Events()));
        Assert.Equal("career.none-left", refused.Reason.Key);
        var after = run.Look();
        Assert.Same(before.Build, after.Build);
        Assert.Equal(CoreTypes.Career(before, playthrough).Money, CoreTypes.Career(after, playthrough).Money);
        Assert.Empty(CoreTypes.Career(after, playthrough).Inventory);

        // Taken out, it is back.
        run.Do(new RemoveItem(4, 1));
        Assert.Equal([(new PartCopy("breadboard", "standard"), 1)], CoreTypes.Career(run.Look(), playthrough).Inventory);
    }

    [Fact]
    public void A_mod_adds_a_tech_with_one_data_file()
    {
        Mod("more-techs", """, "dependencies": { "core": "0.2.0" }""", "techs/bonus.json", """
            { "money": 5, "unlockedParts": { "led-red": {} } }
            """);
        var mods = Load();

        var (_, career) = Started(mods, "career");

        Assert.Empty(mods.Refused);
        Assert.Equal(["bonus", "hard-wired-nop"], career.UnlockedTechs);
        Assert.Equal(36m, career.Money);
    }

    [Fact]
    public void A_mod_that_takes_out_a_part_a_tech_needs_is_refused()
    {
        Mod("no-led", """, "loadAfter": ["core"]""", "parts/led-red.json", "null");

        var mods = Load();

        var refused = Assert.Single(mods.Refused);
        Assert.Equal("no-led", refused.Id);
        Assert.Contains(mods.Items(HostPoints.Parts), part => part.Id == "led-red");
        Assert.Equal(["core", "sandbox"], mods.Mods.Select(mod => mod.Manifest.Id));
    }

    [Theory]
    [InlineData("""{ "unlockedParts": { "nothing": {} } }""")]
    [InlineData("""{ "unlockedParts": { "led-red": { "grade": "gold" } } }""")]
    [InlineData("""{ "unlockedParts": { "led-red": { "sale": "never" } } }""")]
    [InlineData("""{ "partsToPlace": { "nothing": 1 } }""")]
    [InlineData("""{ "partsToPlace": { "wire": 1 } }""")]
    [InlineData("""{ "partsToPlace": { "led-red": 0 } }""")]
    [InlineData("""{ "unlockConditions": { "nothing": {} } }""")]
    [InlineData("""{ "unlockConditions": { "faulty": {} } }""")]
    [InlineData("""{ "money": -1 }""")]
    [InlineData("""{ "successConditions": { "nothing": { "metric": "work-units-per-second", "threshold": 0 } } }""")]
    [InlineData("""{ "successConditions": { "nop": { "metric": "nothing", "threshold": 0 } } }""")]
    public void A_tech_that_names_what_is_not_there_or_waits_for_itself_refuses_its_mod(string tech)
    {
        Mod("more-techs", """, "dependencies": { "core": "0.2.0" }""", "techs/faulty.json", tech);

        var mods = Load();

        Assert.Equal("more-techs", Assert.Single(mods.Refused).Id);
        Assert.Equal(["core", "sandbox"], mods.Mods.Select(mod => mod.Manifest.Id));
    }

    [Fact]
    public void A_mod_changes_a_price_the_Shop_sells_at_it_and_nothing_else_changes()
    {
        var (_, before) = Started(Load(), "career");
        Mod("dear-leds", """, "loadAfter": ["core"]""", "parts/led-red.json", """{ "price": 0.35 }""");

        var (_, after) = Started(Load(), "career");

        Assert.Equal(
            before.Offers.Select(offer => offer.Copy.PartId == "led-red" ? (offer.Copy, 0.35m) : offer),
            after.Offers);
        Assert.Equal(before.Money, after.Money);
        Assert.Equal(before.UnlockedTechs, after.UnlockedTechs);
    }

    [Fact]
    public void Saved_and_opened_again_the_Career_is_as_it_was_and_keeps_the_ids_it_does_not_know()
    {
        var saves = new SaveFolder(Path.Combine(_player.Path, "saves"), new HandClock());
        var opener = new PlaythroughOpener(Options(Path.Combine(_player.Path, "mods")), saves);
        Assert.Null(opener.Create("NOP", ["core", "sandbox"], null, out var id));
        Career left;
        using (var first = Assert.IsType<PlaythroughOpened>(opener.Open(id!)).File)
        {
            var playthrough = Playthrough.Start(opener.Loaded!, first.Save).Playthrough!;
            var run = new NopRun(playthrough, SlowClock, save: first.Write);
            run.Do(new ModCommand(1, CoreTypes.BuyPart(playthrough, "led-red", "standard", 3)));
            run.Do(new ModCommand(2, CoreTypes.BuyPart(playthrough, "breadboard", "standard", 1)));
            run.Do(new PlacePart(3, new("breadboard", "standard"), NopBuild.BoardAt, []));
            left = CoreTypes.Career(run.Look(), playthrough);
            run.Do(new Leave(4));
        }

        // As a mod that brought a part and a tech, now gone, would have left it.
        var file = Assert.Single(Directory.GetFiles(Path.Combine(_player.Path, "saves"), "*.json"));
        var written = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!;
        var data = written["state"]!["core"]!["data"]!;
        data["inventory"]!.AsArray().Add(System.Text.Json.Nodes.JsonNode.Parse("""{ "part": "lost", "grade": "standard", "count": 2 }"""));
        data["unlockedTechs"]!.AsArray().Add("gone");
        File.WriteAllText(file, written.ToJsonString());

        var again = Assert.IsType<PlaythroughOpened>(opener.Open(id!));
        using (again.File)
        {
            var run = new NopRun(again.Playthrough, SlowClock, save: again.File.Write);
            var career = CoreTypes.Career(run.Look(), again.Playthrough);
            Assert.Equal(left.Money, career.Money);
            Assert.Equal(left.Inventory, career.Inventory);
            Assert.Equal(left.UnlockedTechs, career.UnlockedTechs);
            run.Do(new Leave(5));
        }

        var kept = File.ReadAllText(file);
        Assert.Contains("\"lost\"", kept, StringComparison.Ordinal);
        Assert.Contains("\"gone\"", kept, StringComparison.Ordinal);
    }

    private static (Playthrough Playthrough, Career Career) Started(LoadedMods mods, string? mode)
    {
        var empty = new PlaythroughSave(
            "0.0.0", "NOP", default, mode is null ? null : new(mode, mode switch
            {
                "career" => "core",
                "stock" => "test-stock",
                _ => mode,
            }), [], [], [new(SavedWorkbench.MainId, null, 1, [], [])], new Dictionary<string, SavedState>());
        var playthrough = Playthrough.Start(mods, empty).Playthrough!;
        if (mode != "career")
            return (playthrough, null!);

        var loop = new LogicLoop(playthrough);
        loop.RequestSnapshot();
        loop.RunSlice();
        Assert.True(loop.TryTakeSnapshot(out var snapshot));
        return (playthrough, CoreTypes.Career(snapshot, playthrough));
    }

    private void Mod(string id, string more, string file, string text)
    {
        var folder = Path.Combine(_player.Path, id);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, file))!);
        File.WriteAllText(Path.Combine(folder, "mod.json"),
            $$"""{ "id": "{{id}}", "name": "{{id}}", "version": "1.0.0", "host": "0.1.0"{{more}} }""");
        File.WriteAllText(Path.Combine(folder, file), text);
    }

    private LoadedMods Load(string? player = null) => ModLoader.Load(Options(player ?? _player.Path));

    private static ModLoaderOptions Options(string player) =>
        new(Path.Combine(ProgramOutput.Folder, "mods"), player)
        {
            Program = new AppRegistration(),
            PanelsContract = typeof(IPanel).Assembly,
        };
}
