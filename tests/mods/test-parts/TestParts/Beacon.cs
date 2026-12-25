using Electronic.Contract;

namespace TestParts;

/// <summary>Its names come from its data: it registers nothing in code.</summary>
public sealed class PartsMod : IModClass
{
    public void Register(IModRegistry registry)
    {
    }
}

/// <summary>A lamp over the first pin.</summary>
public sealed class Beacon : IPart
{
    public void Draw(IPainter painter) =>
        painter.Ellipse(painter.Pins[0], 50, 50, new PaintColor(0xF0, 0xC0, 0x20));
}
