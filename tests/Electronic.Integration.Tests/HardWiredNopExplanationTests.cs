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
        private static readonly PartData Board = Parts["breadboard"];

        private readonly HashSet<string> _taken = [];
        private readonly List<(string PartId, int Id, string[] Holes)> _placed = [];
        private readonly Dictionary<int, int> _bits = [];
        private long _number;
        private int _lastId;

        public TextBuild()
        {
            var tables = Blocks(Document.Blocks).OfType<Table>().ToList();
            Place("breadboard", NopBuild.BoardAt, []);
            // The two modules lie above the board, clear of its holes.
            Place("power-module", new(400, 1300), []);
            Place("clock-module", new(1600, 1300), []);
            foreach (var row in Rows(tables, "Part"))
                PlacePlanted(row);
            var leds = _placed.Where(each => each.PartId == "led").ToList();
            foreach (var row in Rows(tables, "From"))
            {
                var from = End(row[0], row[1]);
                var to = End(row[1], row[0]);
                Do(new AddWire(++_number, new("wire", PartData.StandardGradeId), from, to));
                Wires++;
                _lastId++;
                // A wire from an address line to the column of an LED's anode makes that LED the bit of that line.
                if (Link(row[0]) is { PartId: "w65c02s", Pin: >= 9 and <= 11 } line)
                    _bits[line.Pin.Value - 9] = leds.Single(led => Column(led.Holes[0]) == Column(to.Hole!)).Id;
            }

            Assert.Equal([0, 1, 2], _bits.Keys.Order());
        }

        public NopRun Run { get; } = NopRun.Empty();

        public int Wires { get; }

        public IEnumerable<(string PartId, int Id, string[] Holes)> Placed => _placed;

        public void Set(string partId, int control, int value) =>
            Run.Do(new SetControl(++_number, _placed.Single(each => each.PartId == partId).Id, control, value));

        public int Count()
        {
            var elements = Run.Look().Run!.Elements;
            return _bits.Sum(bit => elements[bit.Value][0].Brightness > 0.5 ? 1 << bit.Key : 0);
        }

        private static IEnumerable<IReadOnlyList<IReadOnlyList<ExplanationInline>>> Rows(List<Table> tables, string first) =>
            tables.Where(table => Say(table.Rows[0].Cells[0]) == first).SelectMany(table => table.Rows.Skip(1))
                .Select(row => row.Cells);

        private void PlacePlanted(IReadOnlyList<IReadOnlyList<ExplanationInline>> row)
        {
            var id = Link(row[0])!.PartId;
            var first = HoleName().Match(Say(row[1])).Value;
            var at = Board.FindHole(first)!;
            WorkbenchPoint position = new(NopBuild.BoardAt.X + at.X, NopBuild.BoardAt.Y + at.Y);
            if (row.Count == 3)
            {
                var second = End(row[2], row[1]);
                Place(id, position, [new(1, 1, Take(first)), new(2, 1, second.Hole!)]);
                return;
            }

            Place(id, position,
            [
                .. PinLayout.Offsets(Parts[id].Package).Select((offset, i) => new PlantedPin(
                    i + 1, 1, Take(Board.Holes.Single(hole => hole.X == at.X + offset.X && hole.Y == at.Y + offset.Y).Name))),
            ]);
        }

        private void Place(string id, WorkbenchPoint position, PlantedPin[] pins)
        {
            Do(new PlacePart(++_number, new(id, Parts[id].Grades[0].Id), position, pins));
            _placed.Add((id, ++_lastId, [.. pins.Select(pin => pin.Hole)]));
        }

        private void Do(Command command)
        {
            Run.Do(command);
            var refused = Run.Events().Where(each => each is not CommandDone).ToList();
            Assert.True(refused.Count == 0, $"{command}: {string.Join(' ', refused)}");
        }

        /// <summary>Where an end of a wire or a leg plugs in, as a cell says it.</summary>
        private PlugPoint End(IReadOnlyList<ExplanationInline> cell, IReadOnlyList<ExplanationInline> other)
        {
            var (words, link) = (Say(cell), Link(cell));
            if (HoleName().Match(words) is { Success: true } hole)
            {
                // A pin said beside a hole is one whose strip the hole is on.
                if (link is { Pin: { } pin })
                {
                    var planted = _placed.Single(each => each.PartId == link.PartId).Holes[pin - 1];
                    Assert.Equal(Board.FindHole(planted)!.Group, Board.FindHole(hole.Value)!.Group);
                }

                return PlugPoint.AtHole(1, Take(hole.Value));
            }

            if (Rail().Match(words) is { Success: true } rail)
            {
                var row = (rail.Groups[1].Value == "top" ? "t" : "b") + (rail.Groups[2].Value == "+" ? "p" : "n");
                var column = words.Contains("left end") ? 1 : words.Contains("right end") ? 63
                    : HoleName().Match(Say(other)) is { Success: true } near ? Column(near.Value) : 1;
                var x = (column - 1) * Package.PinPitchMils;
                var free = Board.Holes.Where(each => each.Name.StartsWith(row, StringComparison.Ordinal) && !_taken.Contains(each.Name))
                    .MinBy(each => Math.Abs(each.X - x))!;
                return PlugPoint.AtHole(1, Take(free.Name));
            }

            Assert.NotNull(link?.Pin);
            return PlugPoint.AtPin(_placed.Single(each => each.PartId == link.PartId).Id, link.Pin.Value);
        }

        private string Take(string hole)
        {
            Assert.True(_taken.Add(hole), $"The text puts two things in {hole}.");
            return hole;
        }

        private static int Column(string hole) => int.Parse(hole.AsSpan(1), CultureInfo.InvariantCulture);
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

    [GeneratedRegex(@"\b[a-j]\d+\b")]
    private static partial Regex HoleName();

    [GeneratedRegex(@"\b(top|bottom) ([+−]) rail")]
    private static partial Regex Rail();

    [GeneratedRegex(@"(\d+) \[jumper wires\]")]
    private static partial Regex BuyWires();
}
