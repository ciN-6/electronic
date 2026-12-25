using Core.Parts;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Mods;
using Electronic.Tests;

namespace Core.Tests;

/// <summary>The data of the board against the layout of V1, and its drawing against the data.</summary>
/// <remarks>Brought over from BreadboardTests.cs and BreadboardDrawingTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class BreadboardTests
{
    private static readonly Lazy<PartData> Loaded = new(Load);

    private static PartData Board => Loaded.Value;

    [Fact]
    public void The_breadboard_has_830_holes_and_no_pins_at_5()
    {
        Assert.Empty(Board.Pins);
        Assert.Equal(830, Board.Holes.Count);
        Assert.Equal([new(PartData.StandardGradeId, 5.00m)], Board.Grades);
    }

    // The formulas of Breadboard.Layout in V1.
    [Fact]
    public void Every_hole_has_the_name_and_the_place_it_had_in_V1()
    {
        const int pitch = Package.PinPitchMils;
        var expected = new List<(string, int, int)>();
        for (var column = 1; column <= 63; column++)
        {
            for (var row = 0; row < 5; row++)
            {
                expected.Add(($"{"abcde"[row]}{column}", (column - 1) * pitch, 3 * pitch + row * pitch));
                expected.Add(($"{"fghij"[row]}{column}", (column - 1) * pitch, 10 * pitch + row * pitch));
            }
        }

        foreach (var (rail, y) in new[] { ("tp", 0), ("tn", pitch), ("bp", 16 * pitch), ("bn", 17 * pitch) })
        {
            for (var i = 0; i < 50; i++)
                expected.Add(($"{rail}{i + 1}", (2 + i + i / 5) * pitch, y));
        }

        Assert.Equal(expected.Order(), Board.Holes.Select(hole => (hole.Name, hole.X, hole.Y)).Order());
    }

    [Fact]
    public void Each_of_the_63_columns_has_two_strips_of_five_holes_and_each_rail_joins_its_50()
    {
        var groups = Board.Holes.GroupBy(hole => hole.Group, hole => hole.Name).Select(group => group.ToList()).ToList();

        Assert.Equal(126 + 4, groups.Count);
        Assert.Contains(groups, group => group.SequenceEqual(["a1", "b1", "c1", "d1", "e1"]));
        Assert.Contains(groups, group => group.SequenceEqual(["f63", "g63", "h63", "i63", "j63"]));
        foreach (var rail in new[] { "tp", "tn", "bp", "bn" })
            Assert.Contains(groups, group => group.SequenceEqual(Enumerable.Range(1, 50).Select(i => $"{rail}{i}")));
    }

    [Fact]
    public void A_narrow_DIP_straddles_the_groove() =>
        Assert.Equal(DipWidth.Narrow.RowSpacingMils(), Board.FindHole("f10")!.Y - Board.FindHole("e10")!.Y);

    [Fact]
    public void Each_rail_has_a_line_of_its_colour_along_it_beside_its_holes()
    {
        var lines = Drawn().OfType<LineCall>().ToList();

        Assert.Equal(4, lines.Count);
        Assert.All(lines, line => Assert.Equal(line.From.Y, line.To.Y));
        foreach (var (rail, colour, offset) in new[]
        {
            ("tp", Breadboard.PlusRail, -60), ("tn", Breadboard.MinusRail, 60),
            ("bp", Breadboard.PlusRail, -60), ("bn", Breadboard.MinusRail, 60),
        })
        {
            var y = Board.FindHole(rail + "1")!.Y + offset;
            Assert.Contains(lines, line => line.Stroke.Colour == colour && Math.Abs(line.From.Y - y) < 0.001);
        }
    }

    [Fact]
    public void Rows_and_columns_are_named_beside_their_holes_and_never_translated()
    {
        var texts = Drawn().OfType<TextCall>().ToList();

        Assert.All(texts, text => Assert.Null(text.Text.Message));
        foreach (var row in "abcdefghij")
            Assert.Contains(texts, text => text.Text.Marking == $"{row}" && text.At.Y == Board.FindHole($"{row}1")!.Y);
        foreach (var column in new[] { 1, 5, 60 })
            Assert.Equal(2, texts.Count(text => text.Text.Marking == $"{column}" && text.At.X == Board.FindHole($"a{column}")!.X));
    }

    private static List<PaintCall> Drawn()
    {
        var painter = new RecordingPainter();
        new Breadboard().Draw(painter);
        return painter.Calls;
    }

    // The loader refuses a mod whose assembly the tests already hold, as they do Core: the data is read alone, its class
    // taken out by a second mod.
    private static PartData Load()
    {
        using var folder = new TemporaryFolder("core-");
        var data = Path.Combine(RepositoryRoot.Path, "mods", "core", "Core", "Parts", "breadboard.part.json");
        Write("board", "", File.ReadAllText(data));
        Write("no-class", """, "loadAfter": ["board"]""", """{ "class": null }""");

        var mods = ModLoader.Load(new(folder.Path, Path.Combine(folder.Path, "none")) { Program = new HostRegistration() });

        Assert.Empty(mods.Refused);
        return Assert.Single(mods.Items(HostPoints.Parts)).Item;

        void Write(string id, string more, string part)
        {
            var parts = Directory.CreateDirectory(Path.Combine(folder.Path, id, "parts")).FullName;
            File.WriteAllText(Path.Combine(folder.Path, id, "mod.json"),
                $$"""{ "id": "{{id}}", "name": "{{id}}", "version": "1.0.0", "host": "0.1.0"{{more}} }""");
            File.WriteAllText(Path.Combine(parts, "breadboard.json"), part);
        }
    }
}
