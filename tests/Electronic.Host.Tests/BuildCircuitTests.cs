using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Simulation;
using static Electronic.Host.Tests.TestParts;

namespace Electronic.Host.Tests;

/// <summary>Nets form through the metal of boards, wires, the holes pins are planted in and the pins a part joins.</summary>
/// <remarks>Brought over from NetTests.cs and PieceOfMetalTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class BuildCircuitTests
{
    private static readonly PartData Button = new(
        "button", new ModulePackage(4), ["1", "2", "3", "4"], [new(PartData.StandardGradeId, 1)],
        joined: [new(1, 2), new(3, 4)]);

    private static readonly Dictionary<string, PartData> Parts = All.Append(Button).ToDictionary(part => part.Id);

    private readonly List<PlacedPart> _parts = [];
    private readonly List<PlacedWire> _wires = [];

    private int Place(string part, params PlantedPin[] pins)
    {
        _parts.Add(new(_parts.Count + _wires.Count + 1, part, PartData.StandardGradeId, new(0, 0), pins));
        return _parts[^1].Id;
    }

    /// <summary>A two-pin module with its first pin in a hole, to see what that hole is on.</summary>
    private int Probe(int board, string hole) => Place("strip", new PlantedPin(1, board, hole));

    private void Wire(PlugPoint from, PlugPoint to) =>
        _wires.Add(new(_parts.Count + _wires.Count + 1, "wire", PartData.StandardGradeId, from, to));

    private Circuit Circuit() => BuildCircuit.From(new(1, _parts, _wires), Parts, _ => null);

    private static int Net(Circuit circuit, int part, int pin = 1) =>
        circuit.Parts.Single(each => each.Id == part).NetOfPin[pin];

    [Fact]
    public void The_holes_of_a_group_are_one_piece_of_metal_and_no_others()
    {
        var board = Place("board");
        var a5 = Probe(board, "a5");
        var b5 = Probe(board, "b5");
        var c5 = Probe(board, "c5");
        var a6 = Probe(board, "a6");

        var circuit = Circuit();

        Assert.Equal(Net(circuit, a5), Net(circuit, b5));
        Assert.NotEqual(Net(circuit, a5), Net(circuit, c5));
        Assert.NotEqual(Net(circuit, a5), Net(circuit, a6));
    }

    [Fact]
    public void Wires_join_holes_pins_and_boards()
    {
        var left = Place("board");
        var right = Place("board");
        var near = Probe(left, "a1");
        var far = Probe(right, "f10");
        var loose = Place("led");
        Wire(Hole(left, "b1"), Hole(left, "c3"));
        Wire(Hole(left, "d3"), Hole(right, "c10"));
        Wire(PlugPoint.AtPin(loose, 2), PlugPoint.AtPin(near, 1));

        var circuit = Circuit();

        Assert.Equal(Net(circuit, near), Net(circuit, far));
        Assert.Equal(Net(circuit, near), Net(circuit, loose, 2));
        Assert.NotEqual(Net(circuit, near), Net(circuit, loose, 1));
    }

    [Fact]
    public void The_pins_a_part_joins_are_one_piece_of_metal()
    {
        var button = Place("button");

        var circuit = Circuit();

        Assert.Equal(Net(circuit, button, 1), Net(circuit, button, 2));
        Assert.Equal(Net(circuit, button, 3), Net(circuit, button, 4));
        Assert.NotEqual(Net(circuit, button, 1), Net(circuit, button, 3));
        Assert.Equal(2, circuit.NetCount);
    }

    [Fact]
    public void Only_a_pin_makes_a_net_and_a_part_without_one_is_not_in_the_circuit()
    {
        var board = Place("board");
        var strip = Probe(board, "a1");
        Wire(Hole(board, "a2"), Hole(board, "a3"));

        var circuit = Circuit();

        Assert.Equal(strip, Assert.Single(circuit.Parts).Id);
        Assert.Equal(2, circuit.NetCount);
    }

    [Fact]
    public void Nets_are_numbered_in_the_order_of_parts_and_pins()
    {
        var first = Place("strip");
        var second = Place("strip");
        Wire(PlugPoint.AtPin(second, 2), PlugPoint.AtPin(first, 2));

        var circuit = Circuit();

        Assert.Equal((0, 1, 2, 1), (Net(circuit, first, 1), Net(circuit, first, 2), Net(circuit, second, 1), Net(circuit, second, 2)));
    }
}
