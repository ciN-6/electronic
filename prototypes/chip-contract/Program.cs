// PROTOTYPE. dotnet run -c Release
using System.Diagnostics; using ChipContract; using ChipContract.Engine; using ChipContract.Parts; using RetroComputer.Mods.Core.Cpu;

const int A = 0, D = 16, Rwb = 24, Phi2 = 25, High = 26, Low = 27, NotA15 = 28, RamCe = 29, Resb = 30, Nets = 40;
int[] addressPins = [10, 9, 8, 7, 6, 5, 4, 3, 25, 24, 21, 23, 2, 26, 1], dataPins = [11, 12, 13, 15, 16, 17, 18, 19];

Dictionary<int, int> Mem(int ce, int oe, int we, bool cross = false)
{
    var pins = new Dictionary<int, int> { [20] = ce, [22] = oe, [27] = we };
    for (var i = 0; i < 15; i++) pins[addressPins[i]] = A + (cross && i is 2 or 3 && cross ? 5 - i : i);
    for (var i = 0; i < 8; i++) pins[dataPins[i]] = D + i;
    return pins;
}
Circuit Build(string wiring, bool grouped, bool sleep, int extra, ulong seed, int half = 500)
{
    var c = new Circuit(seed, grouped, sleep);
    c.Pull(High, true); c.Pull(Low, false); c.Pull(Resb, true);
    var cpu = new Dictionary<int, int> { [34] = Rwb, [37] = Phi2, [40] = Resb, [4] = High, [6] = High, [38] = High, [2] = High, [36] = High };
    for (var i = 0; i < 16; i++) cpu[i < 12 ? 9 + i : 10 + i] = A + i;
    for (var i = 0; i < 8; i++) cpu[33 - i] = D + i;
    c.Place(new W65C02S(), cpu);
    if (wiring == "nop") for (var i = 0; i < 8; i++) c.Pull(D + i, (0xEA >> i & 1) != 0);
    else
    {
        // LDX #$FF TXS loop: INX  STX $0200  LDA $0200  JSR sub  JMP loop   sub: ADC #1  PHA  PLA  RTS
        var rom = new byte[32768]; Array.Fill(rom, (byte)0xEA);
        byte[] program = [0xA2, 0xFF, 0x9A, 0xE8, 0x8E, 0x00, 0x02, 0xAD, 0x00, 0x02, 0x20, 0x20, 0x80, 0x4C, 0x03, 0x80];
        program.CopyTo(rom, 0); byte[] sub = [0x69, 0x01, 0x48, 0x68, 0x60]; sub.CopyTo(rom, 0x20);
        rom[0x7FFC] = 0x00; rom[0x7FFD] = 0x80;
        c.Place(new Memory(rom, 150, false), Mem(wiring == "rom always on" ? Low : NotA15, Low, High, wiring == "crossed wires"));
        c.Place(new Nand(), new() { [1] = A + 15, [2] = A + 15, [4] = NotA15 });
        c.Place(new Nand(), new() { [1] = NotA15, [2] = Phi2, [4] = RamCe });
        if (wiring != "no ram") c.Place(new Memory(new byte[32768], 55, true), Mem(RamCe, A + 14, Rwb));
        for (var i = 0; i < extra; i++) c.Place(new Memory(new byte[32768], 55, true), Mem(High, High, High));
    }
    c.Clock(Phi2, half); c.Compile(Nets); return c;
}
// The reset line: the pull holds it high; a jump straight to the vector is what matters here, so the CPU is loaded instead.
static void Start(Circuit c, bool nop) { c.PowerOn(); var cpu = (W65C02S)c.Slots.First().Chip; cpu.Load(new W65C02SRegisters((ushort)(nop ? 0 : 0x8000), 0xFF, 0, 0, 0, 0x34)); }

Console.WriteLine("== Same bus cycles whatever the engine does (hash of address, data, RWB over 20 000 cycles)");
foreach (var wiring in new[] { "nop", "right", "crossed wires", "rom always on", "no ram" })
{
    var hashes = new List<string>(); long fights = 0;
    foreach (var (grouped, sleep) in new[] { (true, true), (true, false), (false, true), (false, false) })
    {
        var c = Build(wiring, grouped, sleep, 3, 42); ulong hash = 14695981039346656037;
        var probe = new Group { Slot = c.Slots.First(), Pins = new int[25], Nets = [.. Enumerable.Range(0, 25)] };
        c.OnClockFall = x => { hash = (hash ^ (ulong)x.Read(probe)) * 1099511628211; };
        Start(c, wiring == "nop"); c.Run(20_000_000); hashes.Add(hash.ToString("x16")); fights = c.Contentions;
    }
    Console.WriteLine($"{wiring,-14} {(hashes.Distinct().Count() == 1 ? "identical" : "DIFFERENT " + string.Join(' ', hashes))}  contentions seen: {fights}");
}
{
    var c = Build("right", true, true, 0, 1); Start(c, false); c.Run(200_000);
    Console.WriteLine($"right build, after 200 cycles: {((W65C02S)c.Slots.First().Chip).Registers}");
}
Console.WriteLine("\n== Speed and allocation, 1 MHz clock, median of 5 runs of 0.5 s simulated");
foreach (var (name, wiring, grouped, sleep, extra) in new[] {
    ("NOP wired", "nop", true, true, 0), ("ROM + RAM", "right", true, true, 0), ("same, one wire at a time", "right", false, true, 0),
    ("+20 idle chips", "right", true, true, 20), ("+20, no sleep", "right", true, false, 20), ("ROM always on: contention", "rom always on", true, true, 0) })
{
    var speeds = new List<double>(); long allocated = 0; double wakes = 0;
    for (var run = 0; run < 5; run++)
    {
        var c = Build(wiring, grouped, sleep, extra, 7); Start(c, wiring == "nop"); c.Run(50_000_000);
        var w0 = c.Slots.Sum(s => s.Wakes);
        var clock = Stopwatch.StartNew(); var before = GC.GetAllocatedBytesForCurrentThread();
        c.Run(550_000_000);
        allocated = Math.Max(allocated, GC.GetAllocatedBytesForCurrentThread() - before); clock.Stop();
        speeds.Add(0.5 / clock.Elapsed.TotalSeconds); wakes = (c.Slots.Sum(s => s.Wakes) - w0) / 500_000.0;
    }
    speeds.Sort(); Console.WriteLine($"{name,-28} {speeds[2],6:0.00} MHz   {allocated} bytes allocated   {wakes:0.0} chip wakes per cycle");
}
