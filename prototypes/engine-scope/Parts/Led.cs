// CASE 4: an LED. No IChip at all: the part's data is enough. The host reads the element's current from the solver
// and works out the visual channel, so nothing of the LED runs in the simulation loop.
namespace ChipContract.Parts;
public sealed record OneWayElement(int Anode, int Cathode, double Volts, double Ohms, double MaxAmperes);
public sealed record VisualChannel(string Name, int FromCurrentOf, double ZeroBelow, double FullAt);
public sealed record PartData(string Id, OneWayElement[] Elements, VisualChannel[] Visuals, IChip? Chip);
public static class Led
{
    public static readonly PartData Data = new("core.led", [new(1, 2, 2.0, 10, 0.030)], [new("brightness", 0, 0.001, 0.010)], Chip: null);
}
