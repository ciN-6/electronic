using System.Globalization;
using System.Text.RegularExpressions;
using Electronic.App.Explanations;
using Electronic.Contract;
using Electronic.Host.Builds;

namespace Electronic.Integration.Tests;

/// <summary>
/// The build the tables of an explanation describe, as a reader of it would make it. Its tables are <c>Part | Pin 1</c>,
/// <c>Part | Leg 1 | Leg 2</c> and <c>From | To</c>; a place is a hole such as <c>i17</c>, a rail such as
/// <c>top + rail</c>, or a pin of a module. A module or a part is named by its id, followed by its rank when the tables
/// have several.
/// </summary>
internal sealed partial class ExplanationTables
{
    private readonly IReadOnlyDictionary<string, PartData> _parts;
    private readonly PartData _board;
    private readonly HashSet<string> _taken = [];
    private readonly List<PartStep> _steps = [];
    private readonly List<WireStep> _wires = [];
    private readonly Dictionary<int, string> _bits = [];

    public ExplanationTables(IReadOnlyDictionary<string, PartData> parts, ExplanationDocument document)
    {
        _parts = parts;
        _board = parts["breadboard"];
        var tables = Blocks(document.Blocks).OfType<Table>().ToList();
        Add("breadboard", [], NopBuild.BoardAt);
        // The two modules lie above the board, clear of its holes.
        Add("power-module", [], new(400, 1300));
        Add("clock-module", [], new(1600, 1300));
        foreach (var row in Rows(tables, "Part"))
            Planted(row);
        var leds = _steps.Where(step => step.Copy.PartId == "led-red").ToList();
        foreach (var row in Rows(tables, "From"))
        {
            var from = End(row[0], row[1]);
            var to = End(row[1], row[0]);
            _wires.Add(new(from, to));
            // A wire from an address line to the column of an LED's anode makes that LED the bit of that line.
            if (Link(row[0]) is { PartId: "w65c02s", Pin: >= 9 and <= 11 } line)
                _bits[line.Pin.Value - 9] = leds.Single(led => Column(led.Holes[0]) == Column(to)).Name;
        }
    }

    public IReadOnlyList<PartStep> Parts => _steps;

    public IReadOnlyList<WireStep> Wires => _wires;

    /// <summary>The names of the LEDs on A0, A1 and A2.</summary>
    public IReadOnlyList<string> Leds => [.. _bits.OrderBy(bit => bit.Key).Select(bit => bit.Value)];

    private static IEnumerable<IReadOnlyList<IReadOnlyList<ExplanationInline>>> Rows(List<Table> tables, string first) =>
        tables.Where(table => Say(table.Rows[0].Cells[0]) == first).SelectMany(table => table.Rows.Skip(1))
            .Select(row => row.Cells);

    private void Planted(IReadOnlyList<IReadOnlyList<ExplanationInline>> row)
    {
        var id = Link(row[0])!.PartId;
        var first = HoleName().Match(Say(row[1])).Value;
        var at = _board.FindHole(first)!;
        if (row.Count == 3)
        {
            var second = End(row[2], row[1]);
            Add(id, [Take(first), second], NopBuild.BoardAt);
            return;
        }

        foreach (var offset in PinLayout.Offsets(_parts[id].Package))
            Take(_board.Holes.Single(hole => hole.X == at.X + offset.X && hole.Y == at.Y + offset.Y).Name);
        Add(id, [first], NopBuild.BoardAt);
    }

    private void Add(string id, IReadOnlyList<string> holes, WorkbenchPoint at)
    {
        var rank = _steps.Count(step => step.Copy.PartId == id);
        _steps.Add(new(rank == 0 ? id : $"{id}-{rank}", new(id, _parts[id].Grades[0].Id), holes, at));
    }

    /// <summary>Where an end of a wire or a leg plugs in, as a cell says it.</summary>
    private string End(IReadOnlyList<ExplanationInline> cell, IReadOnlyList<ExplanationInline> other)
    {
        var (words, link) = (Say(cell), Link(cell));
        if (HoleName().Match(words) is { Success: true } hole)
        {
            // A pin said beside a hole is one whose strip the hole is on.
            if (link is { Pin: { } pin })
            {
                var part = _steps.Single(step => step.Copy.PartId == link.PartId);
                var first = _board.FindHole(part.Holes[0])!;
                var offset = PinLayout.Offsets(_parts[link.PartId].Package)[pin - 1];
                var planted = _board.Holes.Single(each => each.X == first.X + offset.X && each.Y == first.Y + offset.Y);
                Assert.Equal(planted.Group, _board.FindHole(hole.Value)!.Group);
            }

            return Take(hole.Value);
        }

        if (Rail().Match(words) is { Success: true } rail)
        {
            var row = (rail.Groups[1].Value == "top" ? "t" : "b") + (rail.Groups[2].Value == "+" ? "p" : "n");
            var column = words.Contains("left end") ? 1 : words.Contains("right end") ? 63
                : HoleName().Match(Say(other)) is { Success: true } near ? Column(near.Value) : 1;
            var x = (column - 1) * Package.PinPitchMils;
            var free = _board.Holes.Where(each => each.Name.StartsWith(row, StringComparison.Ordinal) && !_taken.Contains(each.Name))
                .MinBy(each => Math.Abs(each.X - x))!;
            return Take(free.Name);
        }

        Assert.NotNull(link?.Pin);
        return $"{_steps.Single(step => step.Copy.PartId == link.PartId).Name}.{link.Pin.Value}";
    }

    private string Take(string hole)
    {
        Assert.True(_taken.Add(hole), $"The text puts two things in {hole}.");
        return hole;
    }

    private static int Column(string hole) => int.Parse(hole.AsSpan(1), CultureInfo.InvariantCulture);

    public static ReferenceTarget? Link(IReadOnlyList<ExplanationInline> cell) =>
        cell.OfType<Reference>().FirstOrDefault()?.Target;

    public static string Say(IReadOnlyList<ExplanationInline> inlines) => string.Concat(inlines.Select(inline => inline switch
    {
        PlainText plain => plain.Text,
        InlineCode code => code.Code,
        Emphasis emphasis => Say(emphasis.Inlines),
        Reference reference => Say(reference.Inlines),
        _ => "",
    }));

    public static IEnumerable<ExplanationBlock> Blocks(IEnumerable<ExplanationBlock> blocks) => blocks.SelectMany(block =>
        block is ExplanationList list ? list.Items.SelectMany(Blocks).Prepend(block) : [block]);

    [GeneratedRegex(@"\b[a-j]\d+\b")]
    private static partial Regex HoleName();

    [GeneratedRegex(@"\b(top|bottom) ([+−]) rail")]
    private static partial Regex Rail();
}
