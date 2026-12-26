using Core.Contract;
using Core.Rules;
using Core.Validations;
using Electronic.Contract;

namespace Core.Tests;

/// <summary>The rules that run validations on the main build: trials, records, succeeded techs and what follows.</summary>
/// <remarks>After ValidationTests.cs and BuyMissingPartsTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class ValidationTests
{
    private const long Second = 1_000_000_000;

    private static readonly PartData Led = Part("led-red", false, new GradeData("standard", 0.20m));
    private static readonly PartData Chip = Part("chip", false, new GradeData("standard", 2.5m));
    private static readonly PartData Lever = Part("lever", true, new GradeData("basic", 3m), new GradeData("pro", 9m));
    private static readonly PartData Unsold = Part("unsold", false, new GradeData("standard", 1m));

    private static readonly TechData Start = new(
        "start", money: 10m,
        unlockedParts: [new("led-red"), new("chip"), new("lever", "pro")],
        partsToPlace: [new("led-red", 3), new("chip", 2)],
        successConditions: [new("count", "work-units-per-second", 0)]);

    private static readonly TechData Next = new("next", money: 20m, unlockConditions: ["start"]);

    private readonly IReadOnlyDictionary<string, IValidation> _validations =
        new Dictionary<string, IValidation> { ["count"] = new NopValidation() };

    [Fact]
    public void A_validation_runs_while_the_power_is_on_and_its_part_is_on_the_build()
    {
        var (career, context) = New();
        Assert.Equal(
            new TrialState("start", "count", "work-units-per-second", 0, 0, 16, false, false),
            Assert.Single(context.State.Trials));

        career.PowerChanged(true);
        Assert.Empty(context.Watches);
        career.PowerChanged(false);
        Build(career, context, "led-red", "chip", "led-red", "led-red");
        Assert.Empty(context.Watches);

        career.PowerChanged(true);

        Assert.Equal([1, 3, 4], Assert.Single(context.Watches).PartIds);
        Assert.True(context.State.Trials[0].IsJudging);
        Assert.False(context.State.Trials[0].IsOpen);
    }

    [Fact]
    public void The_state_says_how_far_the_trial_is_once_for_all_that_was_heard_and_only_when_it_changed()
    {
        var (_, context, watch) = Running();
        var published = context.Published;

        var before = context.State;
        Count(watch, 1, 2, 3, 4);
        watch.Deliver();

        Assert.Equal(published + 1, context.Published);
        // Only the trials moved: the rest is not worked out again.
        Assert.Same(before.Offers, context.State.Offers);
        Assert.Same(before.PartsToPlace, context.State.PartsToPlace);
        Assert.Equal((3, true), (context.State.Trials[0].WorkUnits, context.State.Trials[0].IsOpen));
        watch.Show(4);
        watch.Deliver();
        Assert.Equal(published + 1, context.Published);
    }

    [Fact]
    public void A_change_of_the_build_breaks_the_trial()
    {
        var (career, context, watch) = Running();
        Count(watch, 1, 2, 3, 4);
        watch.Deliver();

        // The host drops every watch first.
        context.Watches.Clear();
        Build(career, context, "led-red", "led-red", "led-red", "chip");

        Assert.Equal((0, false), (context.State.Trials[0].WorkUnits, context.State.Trials[0].IsOpen));
        Assert.Single(context.Watches);
    }

    [Fact]
    public void A_complete_trial_keeps_the_record_succeeds_the_tech_for_good_and_unlocks_the_next()
    {
        var (career, context, watch) = Running();
        var asked = context.SavesAsked;
        var money = context.State.Money;

        Count(watch, [.. Enumerable.Range(1, 18)]);
        Assert.Empty(context.State.SucceededTechs);
        watch.Deliver();

        Assert.Equal(["start"], context.State.SucceededTechs);
        Assert.Equal(["next", "start"], context.State.UnlockedTechs);
        Assert.Equal(money + 20m, context.State.Money);
        Assert.True(context.SavesAsked > asked);
        Assert.Empty(context.State.Trials);
        Assert.Empty(context.Watches);
        var record = Assert.Single(context.State.Records);
        Assert.Equal(("start", "count"), (record.TechId, record.ValidationId));
        // 16 steps, one a second.
        Assert.Equal([new MetricValue("work-units-per-second", 1)], record.Values);

        // Switched on again, nothing judges it.
        career.PowerChanged(false);
        career.PowerChanged(true);
        Assert.Empty(context.Watches);
    }

    [Fact]
    public void A_success_is_announced_once_with_what_it_unlocks_which_stays_new_until_it_is_shown()
    {
        var (career, context, watch) = Running();
        // What a new playthrough starts with is no news.
        Assert.Empty(context.Announced);
        Assert.Empty(context.State.NewTechs);

        Count(watch, [.. Enumerable.Range(1, 18)]);
        watch.Deliver();

        Assert.Equal(
            [
                new("career.tech-succeeded", MessageArgument.Key("tech", "tech.start")),
                new("career.tech-unlocked", MessageArgument.Key("tech", "tech.next")),
            ],
            context.Announced);
        Assert.Equal(["next"], context.State.NewTechs);

        var (again, read) = New();
        again.Read(new("0.1.0", career.Write()));
        Assert.Empty(read.Announced);
        Assert.Equal(["next"], read.State.NewTechs);

        Assert.Null(context.Send(new ShowTech("next")));
        Assert.Empty(context.State.NewTechs);
        Assert.Equal(2, context.Announced.Count);
    }

    [Fact]
    public void A_trial_short_of_the_threshold_meets_nothing_and_the_next_one_may()
    {
        var fast = new TechData("start", successConditions: [new("count", "work-units-per-second", 2)]);
        var (_, context, watch) = Running(fast);

        Count(watch, [.. Enumerable.Range(1, 18)]);
        watch.Deliver();
        Assert.Empty(context.State.Records);

        for (var step = 19; step <= 40; step++)
            watch.Show(step & 7, Second / 4);
        watch.Deliver();

        // The first trial to reach the threshold, which the slower steps before are still part of.
        Assert.InRange(Assert.Single(context.State.Records).Values[0].Value, 2, 4);
        Assert.Equal(["start"], context.State.SucceededTechs);
    }

    [Fact]
    public void Success_the_record_and_the_tech_shown_are_saved_and_read_again()
    {
        var (career, context, watch) = Running();
        Count(watch, [.. Enumerable.Range(1, 18)]);
        watch.Deliver();
        Assert.Null(context.Send(new ShowTech("next")));
        var written = career.Write();

        var (again, read) = New();
        again.Read(new("0.1.0", written));

        Assert.Equal(context.State.SucceededTechs, read.State.SucceededTechs);
        Assert.Equal(context.State.Records[0].Values, read.State.Records[0].Values);
        Assert.Equal("next", read.State.ShownTech);
        Assert.Equal(context.State.Money, read.State.Money);
        Assert.Empty(read.State.Trials);
        Assert.Equal(written.GetRawText(), again.Write().GetRawText());
    }

    [Fact]
    public void A_new_playthrough_shows_its_first_tech_and_only_the_player_changes_it()
    {
        var (_, context, watch) = Running();
        Assert.Equal("start", context.State.ShownTech);
        Assert.Equal("career.no-such-tech", context.Send(new ShowTech("next"))!.Key);

        Count(watch, [.. Enumerable.Range(1, 18)]);
        watch.Deliver();

        Assert.Equal("start", context.State.ShownTech);
    }

    [Fact]
    public void The_parts_to_place_say_what_is_placed_what_is_missing_and_what_it_costs()
    {
        var (career, context) = New();
        context.Send(new BuyPart("led-red", "standard", 1));
        context.Build = Summary("led-red", "led-red");

        career.BuildChanged();

        var parts = Assert.Single(context.State.PartsToPlace);
        Assert.Equal(("start", 5m, (Message?)null), (parts.TechId, parts.Total, parts.Refusal));
        Assert.Equal([new("led-red", 3, 2, 0, 0m), new("chip", 2, 0, 2, 5m)], parts.Parts);
    }

    [Fact]
    public void Buying_the_missing_parts_takes_them_all_and_a_second_time_buys_nothing()
    {
        var (_, context) = New();

        Assert.Null(context.Send(new BuyMissingParts("start")));

        Assert.Equal(10m - 0.60m - 5m, context.State.Money);
        Assert.Equal([new(new("chip", "standard"), 2), new(new("led-red", "standard"), 3)], context.State.Inventory);
        var after = context.State.Money;
        Assert.Null(context.Send(new BuyMissingParts("start")));
        Assert.Equal(after, context.State.Money);
        Assert.Equal(0m, context.State.PartsToPlace[0].Total);
    }

    [Theory]
    [InlineData("unsold", 1, "career.not-on-sale")]
    // Only its better grade is on sale: one at a time out of a positive balance.
    [InlineData("lever", 3, "career.money-not-positive")]
    public void Buying_the_missing_parts_is_all_or_nothing(string part, int count, string key)
    {
        var tech = new TechData(
            "start", money: 10m, unlockedParts: [new("led-red"), new("lever", "pro")],
            partsToPlace: [new("led-red", 3), new(part, count)]);
        var (_, context) = New(tech);

        Assert.Equal(key, context.State.PartsToPlace[0].Refusal!.Key);
        Assert.Equal(key, context.Send(new BuyMissingParts("start"))!.Key);

        Assert.Equal(10m, context.State.Money);
        Assert.Empty(context.State.Inventory);
    }

    [Fact]
    public void The_simulation_loop_allocates_nothing_while_the_judge_counts_breaks_and_completes()
    {
        // Unreachable, so that the validation goes on.
        var tech = new TechData("start", successConditions: [new("count", "work-units-per-second", double.MaxValue)]);
        var (_, _, watch) = Running(tech);
        Run();
        var before = GC.GetAllocatedBytesForCurrentThread();

        Run();

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void Run()
        {
            for (var step = 0; step < 1000; step++)
                watch.Show(step % 100 < 90 ? step & 7 : 5);
        }
    }

    [Fact]
    public void A_judge_is_made_as_its_watch_begins_so_that_a_throw_is_that_of_the_observer()
    {
        var (career, context) = New(validation: new Fake(() => throw new InvalidOperationException("no judge")));
        Build(career, context, "led-red", "led-red", "led-red");

        career.PowerChanged(true);

        Assert.Throws<InvalidOperationException>(Assert.Single(context.Watches).Begin);
    }

    [Theory]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(double.NaN)]
    public void A_metric_that_is_not_finite_meets_nothing_and_is_never_saved(double value)
    {
        // The other metric is fine, and would be recorded with it.
        var validation = new Fake(
            () => new NopValidation().CreateJudge(), Metric.WorkUnitsPerSecond, new("odd", _ => value));
        var tech = new TechData("start", successConditions: [new("count", "work-units-per-second", 0)]);
        var (career, context) = New(tech, validation);
        Build(career, context, "led-red", "led-red", "led-red");
        career.PowerChanged(true);
        var watch = Assert.Single(context.Watches);
        watch.Begin();

        Count(watch, [.. Enumerable.Range(1, 18)]);
        watch.Deliver();

        Assert.Empty(context.State.SucceededTechs);
        Assert.Empty(context.State.Records);
        career.Write();
    }

    /// <summary>The count's validation with a judge and metrics of the test's.</summary>
    private sealed class Fake(Func<IJudge> judge, params Metric[] metrics) : IValidation
    {
        public string InterfacePart => "led-red";

        public bool WatchesEveryCopy => true;

        public int TrialLength => 16;

        public IReadOnlyList<Metric> Metrics => metrics;

        public IJudge CreateJudge() => judge();
    }

    private static void Count(CareerContext.Watched watch, params int[] steps)
    {
        foreach (var step in steps)
            watch.Show(step & 7, Second);
    }

    private static BuildSummary Summary(params string[] parts) => new(
        1, [.. parts.Select((id, i) => new BuiltPart(i + 1, new(id, "standard"), CopyCondition.Intact))]);

    private static void Build(Career career, CareerContext context, params string[] parts)
    {
        context.Build = Summary(parts);
        career.BuildChanged();
    }

    private (Career, CareerContext, CareerContext.Watched) Running(TechData? tech = null)
    {
        var (career, context) = New(tech);
        Build(career, context, "led-red", "led-red", "led-red");
        career.PowerChanged(true);
        var watch = Assert.Single(context.Watches);
        watch.Begin();
        return (career, context, watch);
    }

    private (Career, CareerContext) New(TechData? tech = null, IValidation? validation = null)
    {
        var career = new Career();
        var context = new CareerContext([Led, Chip, Lever, Unsold], [tech ?? Start, Next], career,
            validation is null ? _validations : new Dictionary<string, IValidation> { ["count"] = validation });
        career.Begin(context);
        return (career, context);
    }

    private static PartData Part(string id, bool equipment, params GradeData[] grades) =>
        new(id, new TwoLeadPackage(null), ["1", "2"], grades) { IsEquipment = equipment };
}
