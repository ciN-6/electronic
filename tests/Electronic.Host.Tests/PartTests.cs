using Electronic.Contract;
using Electronic.Host.Mods;

namespace Electronic.Host.Tests;

/// <summary>The data of the parts, through the points of the host.</summary>
public sealed class PartTests : IDisposable
{
    private const string Led = """{ "package": { "kind": "two-lead", "maxSpan": 4 }, "pins": ["A", "K"], "price": 0.20 }""";

    private const string Clock =
        """
        {
          "package": { "kind": "module", "pins": 3 }, "pins": ["GND", "+5V", "CLK"], "price": 10,
          "grades": { "slow": {}, "fast": { "price": 30 } }
        }
        """;

    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    private LoadedMods Load() => _mods.Load(new HostRegistration());

    private void Part(string mod, string id, string json)
    {
        _mods.Mod(mod);
        _mods.Write(mod, $"parts/{id}.json", json);
    }

    // A mod after alpha, so that it wins over it.
    private void Change(string id, string json) => Part("bravo", id, json);

    private static PartData Get(LoadedMods loaded, string id) =>
        Assert.Single(loaded.Items(HostPoints.Parts), part => part.Id == id).Item;

    private PartData Read(string json)
    {
        Part("alpha", "x", json);
        var loaded = Load();
        Assert.Empty(loaded.Refused);
        return Get(loaded, "x");
    }

    [Fact]
    public void A_part_without_grades_has_the_standard_one_at_its_price()
    {
        var led = Read(Led);

        Assert.Equal(new TwoLeadPackage(4), led.Package);
        Assert.Equal([new(1, "A"), new(2, "K")], led.Pins);
        Assert.Equal([new("standard", 0.20m)], led.Grades);
        Assert.Null(led.Part);
    }

    [Theory]
    [InlineData("""{ "kind": "board" }""", "[]", 0)]
    [InlineData("""{ "kind": "wire" }""", "null", 0)]
    [InlineData("""{ "kind": "two-lead" }""", """["1", "2"]""", 2)]
    [InlineData("""{ "kind": "dip", "pins": 4, "width": "wide" }""", """["1", "2", "3", "4"]""", 4)]
    [InlineData("""{ "kind": "module", "pins": 1 }""", """["OUT"]""", 1)]
    public void Each_kind_of_package_is_read(string package, string pins, int count)
    {
        var part = Read($$"""{ "package": {{package}}, "pins": {{pins}}, "price": 1 }""");

        Assert.Equal(count, part.Package.PinCount);
        Assert.Equal(count, part.Pins.Count);
    }

    [Fact]
    public void Grades_keep_their_order_and_take_the_price_of_the_part_when_they_have_none()
    {
        Assert.Equal([new("slow", 10), new("fast", 30)], Read(Clock).Grades);
    }

    [Fact]
    public void Blocks_of_holes_make_a_board()
    {
        var board = Read(
            """
            {
              "package": { "kind": "board" }, "price": 5,
              "holes": {
                "top-strips": { "rows": ["a", "b"], "columns": 3, "x": 0, "y": 300, "joined": "column" },
                "top-plus": { "rows": ["tp"], "columns": 6, "x": 200, "y": 0, "joined": "row", "gapEvery": 5 }
              }
            }
            """);

        Assert.Equal(12, board.Holes.Count);
        Assert.Equal(new Hole("b3", 200, 400, 2), board.FindHole("b3"));
        Assert.Equal(board.FindHole("a1")!.Group, board.FindHole("b1")!.Group);
        Assert.NotEqual(board.FindHole("a1")!.Group, board.FindHole("a2")!.Group);
        Assert.Equal(new Hole("tp5", 600, 0, 3), board.FindHole("tp5"));
        Assert.Equal(new Hole("tp6", 800, 0, 3), board.FindHole("tp6"));
    }

    [Theory]
    [InlineData("""{ "kind": "header" }""", "null", "package.kind", "unknown-package")]
    [InlineData("""{ "kind": "two-lead", "maxSpan": 0 }""", """["1", "2"]""", "package.maxSpan", "bad-span")]
    [InlineData("""{ "kind": "dip", "pins": 3, "width": "wide" }""", "[]", "package.pins", "bad-dip-pins")]
    [InlineData("""{ "kind": "dip", "pins": 2, "width": "huge" }""", """["1", "2"]""", "package.width", "bad-width")]
    [InlineData("""{ "kind": "module", "pins": 0 }""", "[]", "package.pins", "bad-module-pins")]
    [InlineData("""{ "kind": "two-lead" }""", """["1"]""", "pins", "pin-count")]
    [InlineData("""{ "kind": "board" }""", """["1"]""", "pins", "pin-count")]
    [InlineData("""{ "kind": "two-lead" }""", """["1", ""]""", "pins.1", "empty-name")]
    public void A_wrong_package_or_pins_refuse_the_mod(string package, string pins, string field, string why) =>
        Refused($$"""{ "package": {{package}}, "pins": {{pins}}, "price": 1 }""", field, why);

    [Theory]
    [InlineData("""{ "price": -1 }""", "price", "negative-price")]
    [InlineData("""{ "grades": { "a": { "price": -1 } } }""", "grades.a.price", "negative-price")]
    [InlineData("""{ "grades": {} }""", "grades", "no-grade")]
    [InlineData("""{ "grades": { "A b": { "price": 1 } } }""", "grades.A b", "bad-grade-id")]
    [InlineData("""{ "grades": { "a": {} } }""", "grades.a.price", "no-price")]
    [InlineData("""{ "price": 1, "holes": { "b": { } } }""", "holes", "holes-without-board")]
    public void A_wrong_price_grade_or_holes_refuse_the_mod(string fields, string field, string why) =>
        Refused($$"""{ "package": { "kind": "wire" }, {{fields.Trim()[1..^1]}} }""", field, why);

    [Theory]
    [InlineData("""{ "rows": [], "columns": 1, "x": 0, "y": 0, "joined": "row" }""", "rows", "no-row")]
    [InlineData("""{ "rows": ["a"], "columns": 0, "x": 0, "y": 0, "joined": "row" }""", "columns", "bad-columns")]
    [InlineData("""{ "rows": ["a"], "columns": 1, "x": 2000000000, "y": 0, "joined": "row" }""", "x", "bad-position")]
    [InlineData("""{ "rows": ["a"], "columns": 1, "x": 0, "y": 0, "joined": "both" }""", "joined", "bad-joined")]
    [InlineData("""{ "rows": ["a"], "columns": 1, "x": 0, "y": 0, "joined": "row", "gapEvery": 0 }""", "gapEvery", "bad-gap")]
    [InlineData("""{ "rows": ["a", "a"], "columns": 1, "x": 0, "y": 0, "joined": "row" }""", "rows", "duplicate-hole")]
    public void A_wrong_block_of_holes_refuses_the_mod(string block, string field, string why) =>
        Refused($$"""{ "package": { "kind": "board" }, "price": 1, "holes": { "b": {{block}} } }""", $"holes.b.{field}", why);

    private void Refused(string json, string field, string why)
    {
        Part("alpha", "x", json);

        var reason = Load().Refusal("alpha", "refused-value").Reason;

        Assert.Equal((field, "parts." + why), (reason.Arg("field"), reason.Arg("reason")));
    }

    [Fact]
    public void An_unknown_field_refuses_the_mod_that_gave_it()
    {
        Part("alpha", "led", Led);
        Change("led", """{ "pirce": 1 }""");

        var loaded = Load();

        Assert.Equal("pirce", loaded.Refusal("bravo", "unknown-data-field").Reason.Arg("field"));
        Assert.Equal(0.20m, Get(loaded, "led").Grades[0].Price);
    }

    [Fact]
    public void A_mod_changes_one_field_of_a_part_or_one_grade_and_adds_one_that_comes_last()
    {
        Part("alpha", "clock", Clock);
        Change("clock", """{ "price": 6, "grades": { "fast": { "price": 25 }, "turbo": {} } }""");

        Assert.Equal([new("slow", 6), new("fast", 25), new("turbo", 6)], Get(Load(), "clock").Grades);
    }

    [Fact]
    public void Null_takes_out_a_grade_the_grades_or_the_part()
    {
        Part("alpha", "clock", Clock);
        _mods.Write("alpha", "parts/other.json", Clock);
        _mods.Write("alpha", "parts/led.json", Led);
        Change("clock", """{ "grades": { "slow": null } }""");
        _mods.Write("bravo", "parts/other.json", """{ "grades": null }""");
        _mods.Write("bravo", "parts/led.json", "null");

        var loaded = Load();

        Assert.Empty(loaded.Refused);
        Assert.Equal([new("fast", 30)], Get(loaded, "clock").Grades);
        Assert.Equal([new("standard", 10)], Get(loaded, "other").Grades);
        Assert.DoesNotContain(loaded.Items(HostPoints.Parts), part => part.Id == "led");
    }

    [Theory]
    [InlineData("""{ "price": 6 }""")]
    [InlineData("""{ "grades": { "fast": { "price": 6 } } }""")]
    public void A_file_that_changes_a_part_nobody_gave_is_ignored(string change)
    {
        Change("led", change);

        var loaded = Load();

        Assert.Empty(loaded.Refused);
        Assert.Empty(loaded.Items(HostPoints.Parts));
        Assert.Equal("package", Assert.Single(loaded.Logged("ignored-item")).Arg("field"));
    }

    [Theory]
    [InlineData("""{ "price": null }""", "refused-value")]
    [InlineData("""{ "package": null }""", "missing-field-broken")]
    public void The_mod_that_takes_out_a_needed_field_is_refused(string change, string why)
    {
        Part("alpha", "clock", Clock);
        Change("clock", change);
        // Loaded after the one at fault, and blameless.
        Part("charlie", "clock", """{ "grades": { "fast": { "price": 40 } } }""");

        var loaded = Load();

        loaded.Refusal("bravo", why);
        Assert.Equal(["alpha", "charlie"], loaded.Ids());
    }

    [Fact]
    public void A_mod_cannot_open_the_points_or_the_folders_of_the_host()
    {
        foreach (var (mod, point, folder) in new[] { ("alpha", "parts", "mine"), ("bravo", "mine", "modes") })
        {
            _mods.Mod(mod, TestMods.Code(mod));
            _mods.CompileClass(mod, mod,
                $"registry.Open(new ExtensionPoint<int>(\"{point}\"), \"{folder}\", new R());",
                members: "class R : IItemReader<int> { public int Read(ItemFields f) => 0; }");
        }

        var loaded = Load();

        Assert.Equal("host", loaded.Refusal("alpha", "point-taken").Reason.Arg("other"));
        Assert.Equal("host", loaded.Refusal("bravo", "folder-taken").Reason.Arg("other"));
    }
}
