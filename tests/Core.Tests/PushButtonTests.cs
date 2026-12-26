using Core.Parts.PushButton;
using Electronic.Contract;
using Electronic.Contract.Electrical;
using Electronic.Simulation;

namespace Core.Tests;

/// <summary>The tactile push-button: paired legs always joined, both sides one net while pressed.</summary>
/// <remarks>Brought over from PushButtonTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class PushButtonTests
{
    [Fact]
    public void It_straddles_the_groove_on_four_legs_with_no_chip_and_a_push_button_control_on_its_actuator()
    {
        var data = CoreParts.Data("push-button");

        Assert.Equal(new DipPackage(4, DipWidth.Narrow), data.Package);
        Assert.Equal([new(PartData.StandardGradeId, 0.50m)], data.Grades);
        Assert.All(data.Electrical.Pins, pin => Assert.Equal(PinKind.Passive, pin.Kind));
        var press = Assert.Single(data.Controls);
        Assert.Equal(("press", ControlKind.PushButton, PushButton.ActuatorBounds), (press.Id, press.Kind, press.Bounds));
        Assert.Null(((IPart)new PushButton()).CreateChip());
    }

    // The engine knows bare metal only: the host puts joined pins on one net.
    [Fact]
    public void Its_legs_facing_each_other_across_the_groove_are_always_joined_and_pressing_joins_both_sides()
    {
        var data = CoreParts.Data("push-button");

        Assert.Equal([new(1, 4), new JoinedPins(2, 3)], data.Joined);
        Assert.Equal([new ContactData(1, 2, control: 0)], data.Electrical.Contacts);
    }

    [Fact]
    public void Pressed_it_ties_a_line_to_ground_against_its_pull_up_and_released_it_lets_it_come_back()
    {
        var bench = new TestCircuit();
        var (vcc, gnd, resb) = (bench.Net(), bench.Net(), bench.Net());
        bench.Supply(vcc, gnd);
        bench.Resistor("resistor-1k", vcc, resb);
        var button = bench.Add("push-button", null, (1, resb), (4, resb), (2, gnd), (3, gnd));
        var engine = bench.Load();
        Assert.Equal(Level.High, engine.Read(resb).Level);

        engine.SetControl(button, 0, 1);
        engine.Advance(1);
        Assert.Equal((Level.Low, Level.High), (engine.Read(resb).Level, engine.Read(vcc).Level));

        engine.SetControl(button, 0, 0);
        engine.Advance(1);
        Assert.Equal(Level.High, engine.Read(resb).Level);
    }

    [Fact]
    public void It_draws_its_actuator_sunk_while_pressed()
    {
        var released = new RecordingPainter { Controls = [0] };
        new PushButton().Draw(released);
        var pressed = new RecordingPainter { Controls = [1] };
        new PushButton().Draw(pressed);

        Assert.NotEqual(released.Calls, pressed.Calls);
        Assert.Contains(released.Calls, call => call is RectangleCall { Rectangle: var body } && body == PushButton.BodyBounds);
        Assert.All(pressed.Calls.OfType<EllipseCall>(), call => Assert.True(PushButton.BodyBounds.Contains(call.Centre)));
    }
}
