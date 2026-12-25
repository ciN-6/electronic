// CASE 1: a logic gate. 74HC1G00.
namespace ChipContract.Parts;
public sealed class Nand : IChip
{
    private PinGroup _inputs, _y;
    public void Declare(IPinDeclarations pins)
    {
        _inputs = pins.Group([1, 2], WakeOn.Change, delay: 8);
        _y = pins.Group([4]);
    }
    public void Wake(in Pins pins) => pins.Write(_y, pins.Read(_inputs) == 0b11 ? 0 : 1);
}
