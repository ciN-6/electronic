using Electronic.Contract;
using Electronic.Contract.Chips;

namespace ProtoProgrammer;

// Throwaway prototype of issue 98. Not to be kept.
public sealed class ProtoMod : IModClass
{
    public void Register(IModRegistry registry)
    {
    }
}

/// <summary>A 28-pin chip which, once powered, drives its eight data pins high: any run of it shows on an LED.</summary>
public sealed class ProtoEeprom : IPart
{
    public IChip CreateChip() => new Chip();

    public void Draw(IPainter painter)
    {
    }

    private sealed class Chip : IChip
    {
        private PinGroup _data;

        public void Declare(IPinDeclarations pins) => _data = pins.Group([11, 12, 13, 15, 16, 17, 18, 19]);

        public void PowerOn(in Pins pins) => pins.WakeIn(150);

        public void Wake(in Pins pins) => pins.Write(_data, 0xFF);
    }
}
