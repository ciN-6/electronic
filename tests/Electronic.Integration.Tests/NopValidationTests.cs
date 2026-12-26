using System.Text.Json;
using Electronic.App;
using Electronic.Contract;
using Electronic.Contract.Panels;
using Electronic.Host;
using Electronic.Host.Builds;
using Electronic.Host.Logic;
using Electronic.Host.Mods;
using Electronic.Host.Saves;
using Electronic.Tests;

namespace Electronic.Integration.Tests;

/// <summary>The trial tech judged on the <see cref="NopBuild"/> and on wrong ones, in a Career, through the loader.</summary>
/// <remarks>After NopValidationTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class NopValidationTests : IDisposable
{
    private const int Frequency = 0, TenHertz = 3;
    private const string Tech = "hard-wired-nop";

    // The grade of the clock module the trial tech sells.
    private static readonly PartCopy SlowClock = new("clock-module", "slow");

    // Where the wires of A0, A1 and A2 start and, led-a0 first, end.
    private static readonly string[] Lines = ["i18", "i19", "i20"], Columns = ["i49", "i42", "i35"];

    private readonly TemporaryFolder _player = new("integration-");

    public void Dispose() => _player.Dispose();

    [Theory]
    [InlineData(0, 1, 2)]
    [InlineData(0, 2, 1)]
    [InlineData(1, 0, 2)]
    [InlineData(1, 2, 0)]
    [InlineData(2, 0, 1)]
    [InlineData(2, 1, 0)]
    public void The_NOP_build_makes_the_tech_succeed_with_the_LEDs_in_any_order(int a0, int a1, int a2)
    {
        var (playthrough, run) = Career(Parts(), Wired((Lines[0], Columns[a0]), (Lines[1], Columns[a1]), (Lines[2], Columns[a2])));

        var seen = Watch(playthrough, run, TimeSpan.FromSeconds(8));

        var state = State(playthrough, run);
        Assert.Equal([Tech], Ids(state, "SucceededTechs"));
        Assert.Empty(state.GetProperty("Trials").EnumerateArray());
        var record = Assert.Single(state.GetProperty("Records").EnumerateArray());
        Assert.Equal("nop", record.GetProperty("ValidationId").GetString());
        // A step of the count every 200 ms at 10 Hz.
        Assert.InRange(record.GetProperty("Values")[0].GetProperty("Value").GetDouble(), 4.5, 5.5);
        Assert.InRange(seen.Most, 10, 15);
        var said = Assert.IsType<Announced>(Assert.Single(run.Events(), each => each is not CommandDone));
        Assert.Equal("career.tech-succeeded", said.Announcement.Key);
    }

    [Theory]
    // All three LEDs on the clock.
    [InlineData("clock.3", "clock.3", "clock.3")]
    // One on the clock beside A0 and A1.
    [InlineData("i18", "i19", "clock.3")]
    [InlineData("clock.3", "i18", "i19")]
    public void LEDs_on_the_clock_never_make_it_succeed(string first, string second, string third)
    {
        var (playthrough, run) = Career(Parts(), Wired((first, Columns[0]), (second, Columns[1]), (third, Columns[2])));

        var seen = Watch(playthrough, run, TimeSpan.FromSeconds(20));

        Assert.InRange(seen.Most, 0, 7);
        Assert.Empty(Ids(State(playthrough, run), "SucceededTechs"));
    }

    [Fact]
    public void Two_LEDs_start_no_trial()
    {
        var parts = Parts().Where(part => part.Name is not ("led-a2" or "a2")).ToList();
        var (playthrough, run) = Career(parts, Wired((Lines[0], Columns[0]), (Lines[1], Columns[1])));

        var seen = Watch(playthrough, run, TimeSpan.FromSeconds(5));

        Assert.Equal((false, 0), seen);
    }

    [Fact]
    public void Four_LEDs_start_no_trial()
    {
        List<PartStep> parts =
        [
            .. Parts(),
            new("led-a3", new("led-red", "standard"), ["h56", "h59"], NopBuild.BoardAt),
            new("a3", new("resistor-220", "standard"), ["j59", "bn48"], NopBuild.BoardAt),
        ];
        var (playthrough, run) = Career(
            parts, Wired((Lines[0], Columns[0]), (Lines[1], Columns[1]), (Lines[2], Columns[2]), ("i21", "i56")));

        var seen = Watch(playthrough, run, TimeSpan.FromSeconds(5));

        Assert.Equal((false, 0), seen);
    }

    [Fact]
    public void A_change_of_the_build_breaks_the_trial_and_operating_a_control_does_not()
    {
        var (playthrough, run) = Career(Parts(), NopBuild.Wires(), spareWires: 1);
        run.Advance(TimeSpan.FromSeconds(1.5));
        var before = Trial(playthrough, run);
        Assert.True(before.Open && before.Units > 2);

        // The clock goes slower, then back.
        run.Set("clock", Frequency, TenHertz - 1);
        run.Set("clock", Frequency, TenHertz);
        Assert.Equal(before, Trial(playthrough, run));

        // The trial goes on: it grows, and one that was never broken completes.
        run.Advance(TimeSpan.FromSeconds(0.5));
        Assert.True(Trial(playthrough, run).Units > before.Units);

        run.Do(new AddWire(1, new("wire", "standard"), PlugPoint.AtHole(1, "a60"), PlugPoint.AtHole(1, "a61")));

        Assert.Equal((false, 0), Trial(playthrough, run));
        run.Advance(TimeSpan.FromSeconds(1));
        Assert.InRange(Trial(playthrough, run).Units, 1, before.Units + 4);
    }

    [Fact]
    public void A_control_operated_in_the_middle_of_a_trial_leaves_it_to_complete()
    {
        var (playthrough, run) = Career(Parts(), NopBuild.Wires());
        run.Advance(TimeSpan.FromSeconds(1.5));
        var before = Trial(playthrough, run);
        Assert.True(before.Open && before.Units is > 2 and < 14);

        run.Set("clock", Frequency, TenHertz - 1);
        run.Set("clock", Frequency, TenHertz);
        run.Advance(TimeSpan.FromSeconds(0.5));
        Assert.True(Trial(playthrough, run).Units > before.Units);

        // Short of the time a trial started again would need.
        run.Advance(TimeSpan.FromSeconds(16 * 0.2 - before.Units * 0.2 + 0.2));

        Assert.Equal([Tech], Ids(State(playthrough, run), "SucceededTechs"));
    }

    [Fact]
    public void In_Sandbox_nothing_is_judged()
    {
        var mods = Load();
        var playthrough = Playthrough.Start(mods, Empty("sandbox")).Playthrough!;
        var run = new NopRun(playthrough, SlowClock);
        run.Place(SlowClock);
        run.Set("clock", Frequency, TenHertz);
        run.Switch(on: true);

        run.Advance(TimeSpan.FromSeconds(8));

        Assert.Null(CoreTypes.State(run.Look(), playthrough));
        Assert.DoesNotContain(run.Events(), each => each is not CommandDone);
    }

    [Fact]
    public void The_success_is_still_there_after_save_and_reopen()
    {
        var saves = new SaveFolder(Path.Combine(_player.Path, "saves"), new HandClock());
        var opener = new PlaythroughOpener(Options(), saves);
        Assert.Null(opener.Create("NOP", ["core", "sandbox"], null, out var id));
        JsonElement left;
        using (var first = Assert.IsType<PlaythroughOpened>(opener.Open(id!)).File)
        {
            var playthrough = Playthrough.Start(opener.Loaded!, first.Save).Playthrough!;
            var run = new NopRun(playthrough, SlowClock, save: first.Write);
            Build(playthrough, run, Parts(), NopBuild.Wires());
            run.Advance(TimeSpan.FromSeconds(8));
            left = State(playthrough, run);
            Assert.Equal([Tech], Ids(left, "SucceededTechs"));
            run.Do(new Leave(2));
        }

        var again = Assert.IsType<PlaythroughOpened>(opener.Open(id!));
        using var file = again.File;
        var reopened = new NopRun(again.Playthrough, SlowClock, save: file.Write);
        var state = State(again.Playthrough, reopened);
        Assert.Equal([Tech], Ids(state, "SucceededTechs"));
        Assert.Equal(left.GetProperty("Records").GetRawText(), state.GetProperty("Records").GetRawText());
        Assert.Equal(left.GetProperty("Money").GetDecimal(), state.GetProperty("Money").GetDecimal());

        reopened.Switch(on: true);
        reopened.Advance(TimeSpan.FromSeconds(1));
        Assert.Empty(State(again.Playthrough, reopened).GetProperty("Trials").EnumerateArray());
    }

    [Fact]
    public void Buying_the_missing_parts_at_once_leaves_only_wires_to_buy()
    {
        var mods = Load();
        var playthrough = Playthrough.Start(mods, Empty("career")).Playthrough!;
        var run = new NopRun(playthrough, SlowClock);
        var asked = State(playthrough, run).GetProperty("PartsToPlace")[0];

        run.Do(new ModCommand(1, CoreTypes.Command(playthrough, "BuyMissingParts", Tech)));

        var state = State(playthrough, run);
        var expected = NopBuild.Parts(SlowClock).GroupBy(part => part.Copy)
            .Select(group => (group.Key, group.Count())).OrderBy(each => each.Key.PartId, StringComparer.Ordinal);
        Assert.Equal(expected, CoreTypes.Career(run.Look(), playthrough).Inventory);
        Assert.Equal(31m - asked.GetProperty("Total").GetDecimal(), state.GetProperty("Money").GetDecimal());
        Assert.Equal(0m, state.GetProperty("PartsToPlace")[0].GetProperty("Total").GetDecimal());
    }

    private static IReadOnlyList<PartStep> Parts() => NopBuild.Parts(SlowClock);

    /// <summary>The wires of the build, those to the LEDs replaced.</summary>
    private static List<WireStep> Wired(params (string From, string To)[] toLeds) =>
    [
        .. NopBuild.Wires().Where(wire => !Lines.Contains(wire.From)),
        .. toLeds.Select(wire => new WireStep(wire.From, wire.To)),
    ];

    /// <summary>A new Career with this build, bought and placed, running at 10 Hz.</summary>
    private (Playthrough Playthrough, NopRun Run) Career(
        IReadOnlyList<PartStep> parts, IReadOnlyList<WireStep> wires, int spareWires = 0)
    {
        var playthrough = Playthrough.Start(Load(), Empty("career")).Playthrough!;
        var run = new NopRun(playthrough, SlowClock);
        Build(playthrough, run, parts, wires, spareWires);
        return (playthrough, run);
    }

    private static void Build(
        Playthrough playthrough, NopRun run, IReadOnlyList<PartStep> parts, IReadOnlyList<WireStep> wires, int spareWires = 0)
    {
        foreach (var bought in parts.GroupBy(part => part.Copy))
            run.Do(new ModCommand(1, CoreTypes.BuyPart(playthrough, bought.Key.PartId, bought.Key.Grade, bought.Count())));
        run.Do(new ModCommand(1, CoreTypes.BuyPart(playthrough, "wire", "standard", wires.Count + spareWires)));
        run.Place(parts, wires);
        run.Set("clock", Frequency, TenHertz);
        run.Switch(on: true);
    }

    /// <summary>Runs, looking every 100 ms: whether a trial was ever open, and the most work units one showed.</summary>
    private static (bool Opened, int Most) Watch(Playthrough playthrough, NopRun run, TimeSpan time)
    {
        var (opened, most) = (false, 0);
        for (var i = 0; i < time.TotalMilliseconds / 100; i++)
        {
            run.Advance(TimeSpan.FromMilliseconds(100));
            var trials = State(playthrough, run).GetProperty("Trials");
            if (trials.GetArrayLength() == 0)
                break;

            opened |= trials[0].GetProperty("IsOpen").GetBoolean();
            most = Math.Max(most, trials[0].GetProperty("WorkUnits").GetInt32());
        }

        return (opened, most);
    }

    private static (bool Open, int Units) Trial(Playthrough playthrough, NopRun run)
    {
        var trial = Assert.Single(State(playthrough, run).GetProperty("Trials").EnumerateArray());
        return (trial.GetProperty("IsOpen").GetBoolean(), trial.GetProperty("WorkUnits").GetInt32());
    }

    private static JsonElement State(Playthrough playthrough, NopRun run) =>
        Assert.NotNull(CoreTypes.State(run.Look(), playthrough));

    private static IEnumerable<string?> Ids(JsonElement state, string field) =>
        state.GetProperty(field).EnumerateArray().Select(id => id.GetString());

    private static PlaythroughSave Empty(string mode) => new(
        "0.0.0", "NOP", default, new(mode, mode == "career" ? "core" : mode), [], [],
        [new(SavedWorkbench.MainId, null, 1, [], [])], new Dictionary<string, SavedState>());

    private LoadedMods Load() => ModLoader.Load(Options());

    private ModLoaderOptions Options() =>
        new(Path.Combine(ProgramOutput.Folder, "mods"), Path.Combine(_player.Path, "mods"))
        {
            Program = new AppRegistration(),
            PanelsContract = typeof(IPanel).Assembly,
        };
}
