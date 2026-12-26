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
/// The explanation of the trial tech, read as the program reads it: what it links to exists, it has the parts bought and
/// the data bus wired as <see cref="NopBuild"/> does without naming a hole, and that build does what it says.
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
    public void Its_parts_table_lists_the_parts_to_place_which_the_build_places()
    {
        using var tech = Tech();
        var toPlace = tech.RootElement.GetProperty("partsToPlace").EnumerateObject()
            .ToDictionary(each => each.Name, each => each.Value.GetInt32());

        var table = Assert.Single(
            Blocks(Document.Blocks).OfType<Table>(), table => Say(table.Rows[0].Cells[0]) == "How many");
        Assert.Equal("Of what", Say(table.Rows[0].Cells[1]));
        var listed = table.Rows.Skip(1).ToDictionary(
            row => Link(row.Cells[1])!.PartId, row => int.Parse(Say(row.Cells[0]), CultureInfo.InvariantCulture));

        Assert.Equal(toPlace.OrderBy(each => each.Key), listed.OrderBy(each => each.Key));
        Assert.Equal(
            toPlace.OrderBy(each => each.Key),
            NopBuild.Parts(NopBuild.SlowClock).GroupBy(each => each.Copy.PartId)
                .ToDictionary(each => each.Key, each => each.Count()).OrderBy(each => each.Key));
    }

    [Fact]
    public void The_wires_it_says_to_buy_are_enough_and_affordable()
    {
        using var tech = Tech();
        var bought = int.Parse(BuyWires().Match(Markdown).Groups[1].Value, CultureInfo.InvariantCulture);

        Assert.True(bought >= NopBuild.Wires().Count + 3, $"{bought} wires for {NopBuild.Wires().Count}");
        var cost = NopBuild.Parts(NopBuild.SlowClock)
                .Sum(step => Parts[step.Copy.PartId].FindGrade(step.Copy.Grade)!.Price)
            + bought * Parts["wire"].Grades[0].Price;
        Assert.InRange(cost, 0, tech.RootElement.GetProperty("money").GetDecimal());
    }

    [Fact]
    public void It_names_no_hole_of_the_breadboard()
    {
        var holes = Parts["breadboard"].Holes.Select(hole => hole.Name).ToHashSet(StringComparer.Ordinal);
        Assert.Superset(new HashSet<string> { "a1", "j63", "tp1", "bn50" }, holes);

        // The source, so that tables, lists, code and links are all read.
        Assert.DoesNotContain(Regex.Matches(Markdown, @"\w+"), word => holes.Contains(word.Value));
    }

    [Fact]
    public void Its_binary_pattern_for_EA_is_the_one_the_build_wires_from_D7_to_D0()
    {
        var written = DataPattern().Match(Markdown).Groups[1].Value;
        var (board, processor) = (Parts["breadboard"], Parts["w65c02s"]);
        var build = NopBuild.Parts(NopBuild.SlowClock);
        var origin = board.FindHole(build.Single(step => step.Copy.PartId == processor.Id).Holes[0])!;
        var offsets = PinLayout.Offsets(processor.Package);
        var pins = processor.Pins.Select(pin => pin.Name).ToList();

        var wired = string.Concat(Enumerable.Range(0, 8).Select(i =>
        {
            // The hole of the data pin, then the resistor that starts on its strip, and the rail it ends on.
            var offset = offsets[pins.IndexOf($"D{7 - i}")];
            var pin = board.Holes.Single(hole => hole.X == origin.X + offset.X && hole.Y == origin.Y + offset.Y);
            var resistor = build.Single(
                step => step.Copy.PartId == "resistor-1k" && board.FindHole(step.Holes[0])!.Group == pin.Group);
            return resistor.Holes[1][..2] switch
            {
                "tp" or "bp" => "1",
                "tn" or "bn" => "0",
                _ => throw new InvalidOperationException($"{resistor.Holes[1]} is on no rail."),
            };
        }));

        Assert.Equal(written, wired);
        Assert.Equal(0xEA, Convert.ToInt32(written, 2));
    }

    [Fact]
    public void Built_and_switched_on_the_three_LEDs_count_from_0_to_7_again_and_again()
    {
        var build = new SoldBuild();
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
        var build = new SoldBuild();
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
        var build = new SoldBuild();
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

    private static JsonDocument Tech() => JsonDocument.Parse(
        File.ReadAllText(Path.Combine(RepositoryRoot.Path, "mods", "core", "Core", "Techs", "hard-wired-nop.tech.json")),
        new() { CommentHandling = JsonCommentHandling.Skip });

    /// <summary>
    /// The <see cref="NopBuild"/> with the clock module as sold, placed by commands on an empty workbench in the Sandbox.
    /// </summary>
    private sealed class SoldBuild
    {
        private readonly IReadOnlyList<PartStep> _parts = NopBuild.Parts(NopBuild.SlowClock);
        private long _number;

        public SoldBuild() => Run.Place(_parts, NopBuild.Wires());

        public NopRun Run { get; } = NopRun.Empty();

        public void Set(string partId, int control, int value) => Run.Do(new SetControl(
            ++_number, NopBuild.IdOf(_parts, _parts.Single(step => step.Copy.PartId == partId).Name), control, value));

        public int Count()
        {
            var elements = Run.Look().Run!.Elements;
            return NopBuild.Leds.Select((led, bit) =>
                elements[NopBuild.IdOf(_parts, led)][0].Brightness > 0.5 ? 1 << bit : 0).Sum();
        }
    }

    private static ReferenceTarget? Link(IReadOnlyList<ExplanationInline> cell) =>
        cell.OfType<Reference>().FirstOrDefault()?.Target;

    private static string Say(IReadOnlyList<ExplanationInline> inlines) => string.Concat(inlines.Select(inline => inline switch
    {
        PlainText plain => plain.Text,
        InlineCode code => code.Code,
        Emphasis emphasis => Say(emphasis.Inlines),
        Reference reference => Say(reference.Inlines),
        _ => "",
    }));

    private static IEnumerable<ExplanationBlock> Blocks(IEnumerable<ExplanationBlock> blocks) => blocks.SelectMany(block =>
        block is ExplanationList list ? list.Items.SelectMany(Blocks).Prepend(block) : [block]);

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

    [GeneratedRegex(@"`\$EA` is `([01]{8})`")]
    private static partial Regex DataPattern();
}
