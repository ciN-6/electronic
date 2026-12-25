// CASE 2: a memory. AT28C256 (150 ns, read only) and AS6C62256 (55 ns): same pinout.
namespace ChipContract.Parts;
public sealed class Memory(byte[] bytes, int accessTime, bool writable) : IChip
{
    private PinGroup _address, _data, _ce, _oe, _we;
    public void Declare(IPinDeclarations pins)
    {
        _address = pins.Group([10, 9, 8, 7, 6, 5, 4, 3, 25, 24, 21, 23, 2, 26, 1], WakeOn.Change, accessTime);
        _data = pins.Group([11, 12, 13, 15, 16, 17, 18, 19], writable ? WakeOn.Change : WakeOn.Never);
        _ce = pins.Group([20], WakeOn.Change, accessTime, select: true);
        _oe = pins.Group([22], WakeOn.Change, accessTime / 2);
        _we = pins.Group([27], WakeOn.Change, accessTime / 2);
    }
    public void PowerOn(in Pins pins) { if (writable) for (var i = 0; i < bytes.Length; i++) bytes[i] = (byte)pins.Random.NextInt32(256); }
    public void Wake(in Pins pins)
    {
        if (pins.IsHigh(_ce)) { pins.Release(_data); pins.Sleep(); return; }
        if (!pins.IsHigh(_we)) { pins.Release(_data); if (writable) bytes[pins.Read(_address)] = (byte)pins.Read(_data); return; }
        if (pins.IsHigh(_oe)) { pins.Release(_data); return; }
        pins.Write(_data, bytes[pins.Read(_address)]);
    }
}
