using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Saves;

namespace Electronic.Host.Tests;

public sealed class SaveCodecTests
{
    private static string Text(PlaythroughSave save) => Encoding.UTF8.GetString(SaveCodec.Write(save));

    private static SaveStatus StatusOf(string json) => SaveCodec.Read(SaveSample.Bytes(json)).Status;

    [Fact]
    public void Everything_of_a_save_is_read()
    {
        var read = SaveCodec.Read(SaveSample.Bytes());

        Assert.Equal(SaveStatus.Ready, read.Status);
        var save = read.Save!;
        Assert.Equal(("0.4.0", "With cheap parts"), (save.Program, save.Name));
        Assert.Equal(new DateTimeOffset(2027, 1, 8, 19, 30, 0, TimeSpan.Zero), save.SavedAt);
        Assert.Equal(new SavedMode("career", "core"), save.Mode);
        Assert.Equal(new SavedMod("more-techs", "More techs", "1.0.0", ModUse.Missing), save.Mods[2]);
        Assert.Equal(["core", "cheap-parts"], save.Models[1].Mods);
        Assert.Equal(new ModulePackage(2), save.Models[1].Shape.Package);
        var bench = Assert.Single(save.Workbenches);
        Assert.Equal(("main", ulong.MaxValue, 4), (bench.Id, bench.Seed, bench.NextId));
        var lcd = bench.Parts[1];
        Assert.Equal((2, 1, new WorkbenchPoint(400, -300)), (lcd.Id, lcd.Model, lcd.Position));
        Assert.Equal([new PlantedPin(1, 1, "a5")], lcd.Pins);
        Assert.Equal(120, lcd.Controls["contrast"]);
        Assert.Equal(["backlight"], lcd.Burnt.Elements);
        Assert.Equal(["out"], lcd.Burnt.Supplies);
        Assert.True(lcd.Burnt.Chip);
        Assert.False(bench.Parts[0].Burnt.Chip);
        Assert.Equal(
            new SavedWire(3, 2, PlugPoint.AtHole(1, "b5"), PlugPoint.AtPin(2, 2)), Assert.Single(bench.Wires));
        Assert.Equal("1.0.0", save.States["more-techs"].Version);
    }

    [Fact]
    public void What_is_written_is_what_was_read()
    {
        var written = Text(SaveSample.Save());

        Assert.Equal(written, Text(SaveCodec.Read(SaveSample.Bytes(written)).Save!));
        // The state blocks hold a field twice, which a node does not take.
        static JsonNode WithoutState(string json) =>
            JsonNode.Parse(Regex.Replace(json, "\"state\": ?\\{.*", "\"state\": {} }", RegexOptions.Singleline))!;
        Assert.True(JsonNode.DeepEquals(WithoutState(SaveSample.Json), WithoutState(written)), written);
    }

    [Fact]
    public void A_state_block_keeps_its_text()
    {
        var written = Text(SaveSample.Save());

        Assert.Contains("""{ "money": 12.50, "name": "\u00e9", "twice": 1, "twice": 2 }""", written);
    }

    [Fact]
    public void Holes_are_written_on_one_line() =>
        Assert.Contains("""[["a5",0,0,0],["b20",1500,100,1],["b5",0,100,0]]""", Text(SaveSample.Save()));

    [Fact]
    public void What_is_empty_is_left_out_and_no_mode_is_null()
    {
        var empty = SaveSample.Save() with
        {
            Mode = null,
            Mods = [],
            Models = [],
            Workbenches = [new("main", null, 1, [], [])],
            States = new Dictionary<string, SavedState>(),
        };

        var written = Text(empty);

        Assert.Contains("\"mode\": null", written);
        Assert.DoesNotContain("seed", written);
        Assert.Null(SaveCodec.Read(SaveSample.Bytes(written)).Save!.Mode);
    }

    [Theory]
    [InlineData("layout", "{}")]
    [InlineData("name", null)]
    [InlineData("name", "null")]
    [InlineData("name", "5")]
    [InlineData("format", null)]
    [InlineData("format", "0")]
    [InlineData("format", "\"1\"")]
    [InlineData("savedAt", "\"yesterday\"")]
    [InlineData("mode", null)]
    [InlineData("mode/extra", "1")]
    [InlineData("mods/0/extra", "1")]
    [InlineData("mods/0/use", "\"gone\"")]
    [InlineData("mods/1/id", "\"core\"")]
    [InlineData("models/0/extra", "1")]
    [InlineData("models/0/mods", "\"core\"")]
    [InlineData("models/0/part", "\"Bread board\"")]
    [InlineData("models/0/shape/extra", "1")]
    [InlineData("models/0/shape/package/pins", "2")]
    [InlineData("models/0/shape/package/kind", "\"ball\"")]
    [InlineData("models/0/shape/holes/0", "[\"a5\",0,0]")]
    [InlineData("models/0/shape/holes/1/0", "\"a5\"")]
    [InlineData("models/1/shape/pins", "[\"VSS\"]")]
    [InlineData("models/1/shape/package", "{\"kind\":\"dip\",\"pins\":3,\"width\":\"narrow\"}")]
    [InlineData("workbenches", "[]")]
    [InlineData("workbenches/0/id", "\"other\"")]
    [InlineData("workbenches/0/extra", "1")]
    [InlineData("workbenches/0/seed", "-1")]
    [InlineData("workbenches/0/nextId", "3")]
    [InlineData("workbenches/0/parts/0/id", "0")]
    [InlineData("workbenches/0/parts/0/id", "2")]
    [InlineData("workbenches/0/wires/0/id", "1")]
    [InlineData("workbenches/0/parts/0/extra", "1")]
    [InlineData("workbenches/0/parts/0/model", "3")]
    [InlineData("workbenches/0/parts/0/model", "-1")]
    [InlineData("workbenches/0/parts/0/model", "2")]
    [InlineData("workbenches/0/parts/0/x", "1.5")]
    [InlineData("workbenches/0/parts/1/pins/0/pin", "3")]
    [InlineData("workbenches/0/parts/1/pins/0/holder", "9")]
    [InlineData("workbenches/0/parts/1/pins/0/hole", "\"z9\"")]
    [InlineData("workbenches/0/parts/1/pins", "[{\"pin\":1,\"holder\":1,\"hole\":\"a5\"},{\"pin\":1,\"holder\":1,\"hole\":\"b5\"}]")]
    [InlineData("workbenches/0/parts/1/controls/contrast", "-1")]
    [InlineData("workbenches/0/parts/1/burnt/extra", "1")]
    [InlineData("workbenches/0/parts/1/burnt/elements", "[1]")]
    [InlineData("workbenches/0/wires/0/model", "0")]
    [InlineData("workbenches/0/wires/0/extra", "1")]
    [InlineData("workbenches/0/wires/0/from/part", "9")]
    [InlineData("workbenches/0/wires/0/from/part", "3")]
    [InlineData("workbenches/0/wires/0/from/hole", "\"z9\"")]
    [InlineData("workbenches/0/wires/0/from/pin", "1")]
    [InlineData("workbenches/0/wires/0/from/hole", null)]
    [InlineData("workbenches/0/wires/0/to/pin", "3")]
    [InlineData("state/core/extra", "1")]
    [InlineData("state/core/data", null)]
    public void A_file_that_is_not_as_expected_is_unreadable(string path, string? value)
    {
        var root = JsonNode.Parse(SaveCodec.Write(SaveSample.Save() with { States = OneState() }))!;
        var steps = path.Split('/');
        var node = root;
        foreach (var step in steps[..^1])
            node = node is JsonArray array ? array[int.Parse(step)]! : node[step]!;
        if (node is JsonArray list)
            list[int.Parse(steps[^1])] = JsonNode.Parse(value!);
        else if (value is null)
            Assert.True(node.AsObject().Remove(steps[^1]), path);
        else
            node[steps[^1]] = JsonNode.Parse(value);

        Assert.Equal(SaveStatus.Unreadable, StatusOf(root.ToJsonString()));
    }

    private static Dictionary<string, SavedState> OneState() =>
        new() { ["core"] = new("1.0.0", SaveSample.Save().States["more-techs"].Data) };

    [Theory]
    [InlineData("\"name\": \"With cheap parts\",", "\"name\": \"a\", \"name\": \"With cheap parts\",")]
    [InlineData("\"contrast\": 120", "\"contrast\": 1, \"contrast\": 120")]
    [InlineData("\"more-techs\": {", "\"core\": {")]
    public void A_field_given_twice_is_unreadable(string field, string twice)
    {
        Assert.Contains(field, SaveSample.Json);

        Assert.Equal(SaveStatus.Unreadable, StatusOf(SaveSample.Json.Replace(field, twice)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("not json")]
    public void What_is_no_save_is_unreadable(string json) => Assert.Equal(SaveStatus.Unreadable, StatusOf(json));

    [Fact]
    public void Bytes_that_are_no_text_are_unreadable()
    {
        var bytes = SaveSample.Bytes();
        bytes[bytes.AsSpan().IndexOf("With"u8)] = 0xFF;

        Assert.Equal(SaveStatus.Unreadable, SaveCodec.Read(bytes).Status);
    }

    [Theory]
    [InlineData("""{ "format": 2, "program": "9.0.0" }""", "9.0.0")]
    [InlineData("""{ "layout": [], "program": "9.0.0", "format": 3, "name": 5 }""", "9.0.0")]
    [InlineData("""{ "format": 2 }""", null)]
    public void A_newer_format_is_told_apart_whatever_the_rest(string json, string? program)
    {
        var read = SaveCodec.Read(SaveSample.Bytes(json));

        Assert.Equal((SaveStatus.TooNew, program, null), (read.Status, read.Program, read.Save));
    }

    [Fact]
    public void A_shape_is_the_placing_of_a_part()
    {
        Hole[] holes = [new("a1", 0, 0, 7), new("a2", 100, 0, 7), new("b1", 0, 100, 2)];
        PartData Board(params Hole[] own) =>
            new("board", new BoardPackage(), [], [new("good", 3)], own);

        var shape = Shape.Of(Board(holes));
        var data = shape.ToPartData("board", "good");

        Assert.Equal(shape, Shape.Of(Board(holes[2], holes[0], holes[1])));
        Assert.Equal(shape, Shape.Of(data));
        Assert.Equal(shape.GetHashCode(), Shape.Of(data).GetHashCode());
        Assert.NotEqual(shape, Shape.Of(Board(holes[0], holes[1])));
        Assert.NotEqual(shape, Shape.Of(Board(holes[0], holes[1], holes[2] with { Group = 7 })));
        Assert.NotEqual(shape, Shape.Of(Board(holes[0], holes[1], holes[2] with { X = 100 })));
        Assert.Equal("good", Assert.Single(data.Grades).Id);
        Assert.Null(data.Part);
        Assert.Equal(data.Holes.Single(hole => hole.Name == "a1").Group, data.Holes.Single(hole => hole.Name == "a2").Group);
    }

    [Theory]
    [InlineData("dip")]
    [InlineData("module")]
    [InlineData("two-lead")]
    [InlineData("endless")]
    public void Each_package_keeps_its_numbers(string kind)
    {
        Package package = kind switch
        {
            "dip" => new DipPackage(2, DipWidth.Wide),
            "module" => new ModulePackage(2),
            "two-lead" => new TwoLeadPackage(5),
            _ => new TwoLeadPackage(),
        };
        var shape = new Shape(package, ["1", "2"], []);
        var save = SaveSample.Save();
        var models = save.Models.ToList();
        models.Add(new("x", "standard", ["core"], shape));

        var read = SaveCodec.Read(SaveCodec.Write(save with { Models = models })).Save!;

        Assert.Equal(shape, read.Models[^1].Shape);
    }
}
