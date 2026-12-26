using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Electronic.App.Explanations;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Builds;
using Electronic.Host.Logic;
using Electronic.Tests;

namespace Electronic.Integration.Tests;

/// <summary>
/// The explanation of the trial tech, read as the program reads it: what it links to exists, and a build made from its
/// tables alone does what it says. Its tables are <c>Part | Pin 1</c>, <c>Part | Leg 1 | Leg 2</c> and
/// <c>From | To</c>; a place is a hole such as <c>i17</c>, a rail such as <c>top + rail</c>, or a pin of a module.
/// </summary>
public sealed partial class HardWiredNopExplanationTests
{
    private const int Frequency = 0, StepMode = 1, Step = 2, Press = 0;

    private static readonly IReadOnlyDictionary<string, PartData> Parts =
        Playthrough.From(NopRun.LoadShipped()).Parts.ToDictionary(part => part.Id);

    private static readonly string Markdown = NopRun.LoadShipped().Documents["en"]["techs/hard-wired-nop"];

    private static readonly ExplanationDocument Document =
        ExplanationReader.Read(Markdown, id => Parts.TryGetValue(id, out var part) ? part.Pins.Count : null);

    [Fact]
    public void All_of_it_can_be_shown_and_each_link_to_a_pin_says_that_pins_name()
    {
        Assert.Empty(Blocks(Document.Blocks).OfType<Unreadable>());
        var inlines = Inlines(Document.Blocks).ToList();
        Assert.Empty(inlines.OfType<UnreadableInline>());

        var links = inlines.OfType<Reference>().ToList();
        Assert.NotEmpty(links);
        Assert.All(links.Where(link => link.Target.Pin is not null), link => Assert.Equal(
            Parts[link.Target.PartId].Pins[link.Target.Pin!.Value - 1].Name, Say(link.Inlines)));
    }

    [Fact]
    public void It_speaks_only_of_the_build() => Assert.DoesNotMatch(
        new Regex(@"\b(game|play(er|through)?|simulat\w*|video|Eater|Arduino|tech|money|price|cost)\b", RegexOptions.IgnoreCase),
        Markdown);

    [Fact]
    public void Its_tables_place_the_parts_to_place_and_the_wires_it_says_to_buy_are_enough_and_affordable()
    {
        var build = new TextBuild();

        using var tech = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(RepositoryRoot.Path, "mods", "core", "Core", "Techs", "hard-wired-nop.tech.json")),
            new() { CommentHandling = JsonCommentHandling.Skip });
        var toPlace = tech.RootElement.GetProperty("partsToPlace").EnumerateObject()
            .ToDictionary(each => each.Name, each => each.Value.GetInt32());
        Assert.Equal(
            toPlace.OrderBy(each => each.Key),
            build.Placed.GroupBy(each => each.PartId).ToDictionary(each => each.Key, each => each.Count()).OrderBy(each => each.Key));

        var bought = int.Parse(BuyWires().Match(Markdown).Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.InRange(bought, build.Wires + 3, build.Wires + 15);
        Assert.True(
            toPlace.Sum(each => each.Value * Parts[each.Key].Grades[0].Price) + bought * Parts["wire"].Grades[0].Price
                <= tech.RootElement.GetProperty("money").GetDecimal());
    }

    [Fact]
    public void Built_from_its_tables_and_switched_on_the_three_LEDs_count_from_0_to_7_again_and_again()
    {
        var build = new TextBuild();
        // The knob at its highest, as the text says: one click a step.
        build.Set("clock-module", Frequency, Parts["clock-module"].OpenPositions(Frequency, "slow") - 1);
        build.Run.Switch(on: true);

        var shown = new List<int>();
        for (var look = 0; look < 270; look++)
        {
            build.Run.Advance(TimeSpan.FromMilliseconds(20));
            var count = build.Count();
            if (shown.Count == 0 || shown[^1] != count)
                shown.Add(count);
        }

        int[] lap = [0, 1, 2, 3, 4, 5, 6, 7];
        Assert.Equal([.. lap, .. lap, 0], shown.SkipWhile(count => count != 0).Take(17));
    }

    [Fact]
    public void After_a_reset_at_one_tick_a_second_the_LEDs_show_4_then_5_then_2_and_count_from_there()
    {
        var build = new TextBuild();
        build.Run.Switch(on: true);
        build.Set("push-button", Press, 1);
        build.Run.Advance(TimeSpan.FromSeconds(2.5));
        build.Set("push-button", Press, 0);

        // Ten looks a second, for the twenty ticks that follow.
        var looks = new List<int>();
        for (var look = 0; look < 200; look++)
        {
            build.Run.Advance(TimeSpan.FromMilliseconds(100));
            looks.Add(build.Count());
        }

        var shown = looks.Where((count, i) => i == 0 || looks[i - 1] != count).ToList();
        var vector = string.Join(' ', shown).IndexOf("4 5 2 3 4 5 6 7 0 1", StringComparison.Ordinal);
        Assert.True(vector >= 0, string.Join(' ', shown));
        // Reached within the seven ticks of the reset, and each number of the count then lasts two ticks.
        Assert.InRange(looks.IndexOf(2, looks.IndexOf(5)), 1, 80);
        Assert.InRange(looks.Count(count => count == 7), 18, 22);
    }

    [Fact]
    public void In_step_mode_the_count_moves_by_one_every_two_presses()
    {
        var build = new TextBuild();
        build.Set("clock-module", StepMode, 1);
        build.Run.Switch(on: true);
        build.Run.Advance(TimeSpan.FromMilliseconds(100));
        Tick();
        var before = Tick();
        for (var pair = 1; pair <= 8; pair++)
        {
            Tick();
            Assert.Equal((before + pair) & 7, Tick());
        }

        int Tick()
        {
            build.Set("clock-module", Step, 1);
            build.Run.Advance(TimeSpan.FromMilliseconds(40));
            build.Set("clock-module", Step, 0);
            build.Run.Advance(TimeSpan.FromMilliseconds(40));
            build.Run.Look();
            build.Run.Advance(TimeSpan.FromMilliseconds(8));
            return build.Count();
        }
    }

    /// <summary>What the tables say, placed by commands on an empty workbench in the Sandbox.</summary>
    private sealed class TextBuild
    {
        private readonly ExplanationTables _tables = new(Parts, Document);
        private long _number;

        public TextBuild() => Run.Place(_tables.Parts, _tables.Wires);

        public NopRun Run { get; } = NopRun.Empty();

        public int Wires => _tables.Wires.Count;

        public IEnumerable<(string PartId, int Id, IReadOnlyList<string> Holes)> Placed =>
            _tables.Parts.Select((step, i) => (step.Copy.PartId, i + 1, step.Holes));

        public void Set(string partId, int control, int value) =>
            Run.Do(new SetControl(++_number, Placed.Single(each => each.PartId == partId).Id, control, value));

        public int Count()
        {
            var elements = Run.Look().Run!.Elements;
            return _tables.Leds.Select((led, bit) =>
                elements[NopBuild.IdOf(_tables.Parts, led)][0].Brightness > 0.5 ? 1 << bit : 0).Sum();
        }
    }

    private static ReferenceTarget? Link(IReadOnlyList<ExplanationInline> cell) => ExplanationTables.Link(cell);

    private static string Say(IReadOnlyList<ExplanationInline> inlines) => ExplanationTables.Say(inlines);

    private static IEnumerable<ExplanationBlock> Blocks(IEnumerable<ExplanationBlock> blocks) => ExplanationTables.Blocks(blocks);

    private static IEnumerable<ExplanationInline> Inlines(IEnumerable<ExplanationBlock> blocks) =>
        Blocks(blocks).SelectMany(block => block switch
        {
            Heading heading => heading.Inlines,
            Paragraph paragraph => paragraph.Inlines,
            Table table => table.Rows.SelectMany(row => row.Cells).SelectMany(cell => cell),
            _ => [],
        }).SelectMany(Flatten);

    private static IEnumerable<ExplanationInline> Flatten(ExplanationInline inline) => inline switch
    {
        Emphasis emphasis => emphasis.Inlines.SelectMany(Flatten),
        Reference reference => reference.Inlines.SelectMany(Flatten).Prepend(inline),
        _ => [inline],
    };

    [GeneratedRegex(@"(\d+) \[jumper wires\]")]
    private static partial Regex BuyWires();
}
