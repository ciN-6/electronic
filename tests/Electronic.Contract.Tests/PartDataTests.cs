using Electronic.Contract.Electrical;

namespace Electronic.Contract.Tests;

/// <remarks>Brought over from PartDataTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class PartDataTests
{
    private static readonly string[] InverterPins = ["A", "GND", "Y", "VCC"];

    private static readonly GradeData[] Standard = [new(PartData.StandardGradeId, 0.50m)];

    [Fact]
    public void A_part_keeps_its_data_and_numbers_its_pins_from_one()
    {
        var part = Inverter();

        Assert.Equal("inverter", part.Id);
        Assert.Equal(new DipPackage(4, DipWidth.Narrow), part.Package);
        Assert.Equal([new(1, "A"), new(2, "GND"), new(3, "Y"), new(4, "VCC")], part.Pins);
        Assert.Empty(part.Holes);
        Assert.Null(part.Part);
        Assert.Null(part.FindHole("a1"));
    }

    [Fact]
    public void The_keys_of_its_texts_come_from_its_ids()
    {
        var part = Inverter();

        Assert.Equal("part.inverter", part.NameKey);
        Assert.Equal("part.inverter.grade.fast", part.GradeNameKey("fast"));
    }

    [Fact]
    public void A_grade_is_found_by_its_id()
    {
        var part = Inverter(grades: [new("slow", 1), new("fast", 3)]);

        Assert.Equal(3, part.FindGrade("fast")!.Price);
        Assert.Null(part.FindGrade("standard"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("test.inverter")]
    [InlineData("Inverter")]
    public void An_id_has_no_prefix(string id) => Assert.Throws<ArgumentException>(() => Inverter(id));

    [Fact]
    public void The_package_has_as_many_pins_as_the_part() =>
        Assert.Throws<ArgumentException>(() => Inverter(package: new DipPackage(8, DipWidth.Narrow)));

    [Fact]
    public void Grades_are_at_least_one_with_ids_of_their_own_and_no_negative_price()
    {
        Assert.Throws<ArgumentException>(() => Inverter(grades: []));
        Assert.Throws<ArgumentException>(() => Inverter(grades: [new("slow", 1), new("slow", 2)]));
        Assert.Throws<ArgumentException>(() => Inverter(grades: [new("slow", -1)]));
    }

    [Fact]
    public void Only_a_board_has_holes_each_of_a_name_of_its_own()
    {
        Hole[] holes = [new("a1", 0, 0, 0), new("a2", 100, 0, 1)];

        var board = new PartData("board", new BoardPackage(), [], Standard, holes);

        Assert.Equal(holes[1], board.FindHole("a2"));
        Assert.Throws<ArgumentException>(() => new PartData("board", new BoardPackage(), [], Standard, [holes[0], holes[0]]));
        Assert.Throws<ArgumentException>(() => new PartData("wire", new WirePackage(), [], Standard, holes));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void A_DIP_has_an_even_number_of_pins(int pins) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new DipPackage(pins, DipWidth.Narrow));

    [Fact]
    public void Packages_say_their_geometry()
    {
        Assert.Equal(100, Package.PinPitchMils);
        Assert.Equal(300, DipWidth.Narrow.RowSpacingMils());
        Assert.Equal(600, DipWidth.Wide.RowSpacingMils());
        Assert.Equal(2, new TwoLeadPackage().PinCount);
        Assert.Null(new TwoLeadPackage().MaxSpan);
        Assert.Equal(16, new ModulePackage(16).PinCount);
        Assert.Equal(0, new BoardPackage().PinCount);
        Assert.Equal(0, new WirePackage().PinCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => new TwoLeadPackage(0));
    }

    [Fact]
    public void A_package_puts_its_pins_from_the_origin_of_the_part()
    {
        Assert.Equal(
            [new(0, 0), new(100, 0), new(100, -300), new(0, -300)],
            PinLayout.Offsets(new DipPackage(4, DipWidth.Narrow)));
        Assert.Equal([new(0, 0), new(100, 0), new(200, 0)], PinLayout.Offsets(new ModulePackage(3)));
        Assert.Equal([new(0, 0), new(400, 0)], PinLayout.Offsets(new TwoLeadPackage()));
        Assert.Empty(PinLayout.Offsets(new BoardPackage()));
    }

    [Fact]
    public void The_one_way_elements_and_supplies_have_ids_their_rank_when_none_is_given()
    {
        var electrical = new ElectricalData
        {
            Pins = [new(1, PinKind.Passive), new(2, PinKind.Passive)],
            OneWayElements = [new(1, 2, 2, 25), new(2, 1, 2, 25)],
            Supplies = [new(1, 2, 5)],
        };
        PartData Part(string[]? elements = null, string[]? supplies = null) => new(
            "lamp", new ModulePackage(2), ["A", "K"], Standard, electrical: electrical,
            elementIds: elements, supplyIds: supplies);

        Assert.Equal(["0", "1"], Part().ElementIds);
        Assert.Equal(["0"], Part().SupplyIds);
        Assert.Equal(["red", "green"], Part(["red", "green"]).ElementIds);
        Assert.Equal(["out"], Part(supplies: ["out"]).SupplyIds);
        Assert.Throws<ArgumentException>(() => Part(["red"]));
        Assert.Throws<ArgumentException>(() => Part(["red", "red"]));
        Assert.Throws<ArgumentException>(() => Part(supplies: []));
    }

    private static PartData Inverter(
        string id = "inverter", Package? package = null, GradeData[]? grades = null) =>
        new(id, package ?? new DipPackage(4, DipWidth.Narrow), InverterPins, grades ?? Standard);
}
