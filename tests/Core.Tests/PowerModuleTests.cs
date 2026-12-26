using Core.Parts.PowerModule;
using Electronic.Contract;
using Electronic.Contract.Electrical;
using Electronic.Simulation;

namespace Core.Tests;

/// <summary>The 5 V power module: a supply between its two pins, with its power LED across it.</summary>
/// <remarks>Brought over from PowerModuleTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class PowerModuleTests
{
    /// <summary>The module's board, as the package of a module of two pins has it.</summary>
    private static readonly PaintRectangle Board = new(-100, -700, 300, 640);

    [Fact]
    public void The_power_module_is_a_module_of_two_pins_5_V_then_ground_with_no_chip_at_3()
    {
        var data = CoreParts.Data("power-module");

        Assert.Equal(["+5V", "GND"], data.Pins.Select(pin => pin.Name));
        Assert.Equal(new ModulePackage(2), data.Package);
        Assert.Equal([new(PartData.StandardGradeId, 3.00m)], data.Grades);
        Assert.Empty(data.Controls);
        Assert.Null(((IPart)new PowerModule()).CreateChip());
        Assert.Equal([new SupplyData(1, 2, 5)], data.Electrical.Supplies);
        Assert.Equal(
            new OneWayElementData(1, 2, 2, 300) { Light = new(0.001, 0.010) },
            Assert.Single(data.Electrical.OneWayElements));
    }

    [Fact]
    public void Switched_on_it_holds_5_V_between_its_pins_and_its_LED_shines()
    {
        var bench = new TestCircuit();
        var (plus, ground) = (bench.Net(), bench.Net());
        var module = bench.Supply(plus, ground);
        var engine = bench.Load();

        Assert.Equal(5, engine.Read(plus).Volts - engine.Read(ground).Volts, 6);
        Assert.Equal(0.010, engine.Current(module, 0), 6);
        Assert.Equal(1, engine.Brightness(module, 0));
    }

    [Fact]
    public void Joined_to_another_supply_the_wrong_way_it_burns_out_after_half_a_second_and_its_LED_goes_dark()
    {
        var bench = new TestCircuit();
        var (plus, ground) = (bench.Net(), bench.Net());
        var first = bench.Supply(plus, ground);
        var second = bench.Supply(ground, plus);
        var engine = bench.Load();

        engine.Advance(499_999_999);
        Assert.False(engine.IsSupplyBurnt(first, 0));
        engine.Advance(1);

        Assert.True(engine.IsSupplyBurnt(first, 0) && engine.IsSupplyBurnt(second, 0));
        Assert.Equal((0, 0), (engine.Brightness(first, 0), engine.Brightness(second, 0)));
        Assert.Equal((true, true), (engine.Read(plus).IsFloating, engine.Read(ground).IsFloating));
    }

    [Fact]
    public void It_draws_a_board_of_components_inside_its_board_its_pins_named_above_them()
    {
        var painter = new RecordingPainter();

        new PowerModule().Draw(painter);

        var texts = painter.Calls.OfType<TextCall>().ToList();
        Assert.All(texts, text => Assert.Null(text.Text.Message));
        Assert.Contains(texts, text => text.Text.Marking == "5 V");
        var names = texts.Where(text => text.Text.Marking != "5 V").ToList();
        Assert.Equal([("+5V", 0.0), ("GND", 100.0)], names.Select(text => (text.Text.Marking!, text.At.X)));
        Assert.All(names, text => Assert.InRange(text.Size, 32, 36));
        AssertInsideTheBoard(painter.Calls);
    }

    [Fact]
    public void Its_LED_glows_inside_the_board_only_while_current_goes_through_it()
    {
        var off = new RecordingPainter();
        new PowerModule().DrawLight(off);
        var dark = new RecordingPainter { Elements = [new(0, 0)] };
        new PowerModule().DrawLight(dark);
        var on = new RecordingPainter { Elements = [new(1, 0)] };
        new PowerModule().DrawLight(on);

        Assert.Empty(off.Calls);
        Assert.Empty(dark.Calls);
        Assert.Contains(on.Calls.OfType<EllipseCall>(), glow => glow.Fill == PowerModule.Glow);
        AssertInsideTheBoard(on.Calls);
    }

    private static void AssertInsideTheBoard(IEnumerable<PaintCall> calls)
    {
        foreach (var call in calls)
        {
            var (left, top, right, bottom) = call switch
            {
                LineCall line => Around(PaintRectangle.Between(line.From, line.To), line.Stroke),
                RectangleCall rectangle => Around(rectangle.Rectangle, rectangle.Stroke),
                EllipseCall e => Around(new(e.Centre.X - e.RadiusX, e.Centre.Y - e.RadiusY, 2 * e.RadiusX, 2 * e.RadiusY), e.Stroke),
                PathCall path => Around(Covered(path.Path), path.Stroke),
                TextCall text => Around(new(text.At.X - text.Text.Marking!.Length * 0.31 * text.Size, text.At.Y - 0.5 * text.Size, text.Text.Marking.Length * 0.62 * text.Size, text.Size), null),
                _ => throw new InvalidOperationException(call.ToString()),
            };
            Assert.True(left >= Board.X && top >= Board.Y && right <= Board.Right && bottom <= Board.Bottom, call.ToString());
        }
    }

    private static (double Left, double Top, double Right, double Bottom) Around(PaintRectangle rectangle, PaintStroke? stroke)
    {
        var half = (stroke?.Thickness ?? 0) / 2;
        return (rectangle.X - half, rectangle.Y - half, rectangle.Right + half, rectangle.Bottom + half);
    }

    /// <summary>The rectangle around the points a path goes through; its arcs stay within their end points' chord and radius.</summary>
    private static PaintRectangle Covered(PaintPath path)
    {
        var points = path.Segments.SelectMany(segment => segment switch
        {
            MoveTo move => [move.To],
            LineTo line => [line.To],
            ArcTo arc => [arc.To],
            _ => Array.Empty<PaintPoint>(),
        }).ToList();
        return PaintRectangle.Between(
            new(points.Min(point => point.X), points.Min(point => point.Y)),
            new(points.Max(point => point.X), points.Max(point => point.Y)));
    }
}
