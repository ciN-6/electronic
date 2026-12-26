using Core.Parts.Led;
using Core.Parts.Resistor;
using Electronic.Contract;
using Electronic.Contract.Electrical;

namespace Core.Tests;

/// <summary>What the two-lead parts draw over their package.</summary>
/// <remarks>Brought over from ResistorTests.cs and LedTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class PartDrawingTests
{
    [Fact]
    public void The_1k_bands_read_brown_black_red_gold_from_the_first_lead() =>
        Bands(new Resistor1k(), Resistor.DigitColours[1], Resistor.DigitColours[0], Resistor.DigitColours[2]);

    [Fact]
    public void The_220_bands_read_red_red_brown_gold() =>
        Bands(new Resistor220(), Resistor.DigitColours[2], Resistor.DigitColours[2], Resistor.DigitColours[1]);

    [Theory]
    [InlineData("resistor-220", 220)]
    [InlineData("resistor-1k", 1000)]
    public void A_resistor_is_a_resistance_between_its_two_leads(string id, double ohms)
    {
        var data = CoreParts.Data(id);

        Assert.Equal([new ResistorData(1, 2, ohms)], data.Electrical.Resistors);
        Assert.Equal(new TwoLeadPackage(6), data.Package);
        Assert.Equal([new(PartData.StandardGradeId, 0.10m)], data.Grades);
    }

    [Fact]
    public void The_dome_of_the_LED_lies_between_its_leads_flat_on_the_cathode_s_side()
    {
        var painter = new RecordingPainter(new(0, 0), new(300, 0));

        new LedRed().Draw(painter);

        var dome = painter.Calls.OfType<EllipseCall>().First();
        Assert.Equal((new PaintPoint(150, 0), LedRed.Radius, LedRed.Dome), (dome.Centre, dome.RadiusX, dome.Fill!.Value));
        var flat = Assert.Single(painter.Calls.OfType<LineCall>());
        Assert.True(flat.From.X > 150 && flat.To.X == flat.From.X);
    }

    [Fact]
    public void Leads_in_one_point_draw_nothing()
    {
        foreach (var part in new IPart[] { new LedRed(), new Resistor220() })
        {
            var painter = new RecordingPainter(new(0, 0), new(0, 0));

            part.Draw(painter);

            Assert.Empty(painter.Calls);
        }
    }

    private static void Bands(IPart resistor, PaintColor first, PaintColor second, PaintColor multiplier)
    {
        var painter = new RecordingPainter(new(0, 0), new(500, 0));

        resistor.Draw(painter);

        var bands = painter.Calls.OfType<PathCall>().ToList();
        Assert.Equal([first, second, multiplier, Resistor.Gold], bands.Select(band => band.Fill!.Value));
        var starts = bands.Select(band => ((MoveTo)band.Path.Segments[0]).To.X).ToList();
        Assert.Equal(starts.Order(), starts);
    }
}
