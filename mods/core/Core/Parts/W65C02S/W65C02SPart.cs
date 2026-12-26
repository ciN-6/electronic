using Electronic.Contract;
using Electronic.Contract.Chips;

namespace Core.Parts.W65C02S;

/// <summary>
/// The part <c>w65c02s</c>: its chip, and nothing to draw over its package. Its pins, delays apart, are in
/// <c>w65c02s.part.json</c>.
/// </summary>
/// <remarks>Brought over from PartClasses.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class W65C02SPart : IPart
{
    public IChip CreateChip() => new W65C02SChip();

    public void Draw(IPainter painter)
    {
    }
}
