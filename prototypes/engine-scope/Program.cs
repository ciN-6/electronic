using System.Diagnostics; using ChipContract; using ChipContract.Engine; using ChipContract.Parts; using RetroComputer.Mods.Core.Cpu;
const int A = 0, D = 16, Rwb = 24, Phi2 = 25, High = 26, Low = 27, NotA15 = 28, RamCe = 29, Resb = 30, Nets = 40;
int[] ap = [10, 9, 8, 7, 6, 5, 4, 3, 25, 24, 21, 23, 2, 26, 1], dp = [11, 12, 13, 15, 16, 17, 18, 19];
Dictionary<int, int> Mem(int ce, int oe, int we) { var p = new Dictionary<int, int> { [20] = ce, [22] = oe, [27] = we }; for (var i = 0; i < 15; i++) p[ap[i]] = A + i; for (var i = 0; i < 8; i++) p[dp[i]] = D + i; return p; }
Circuit Build(string wiring, int leds, bool transient, bool weigh, bool grp = true)
{
    var c = new Circuit(7, grp) { Weigh = weigh }; c.Pull(High, true); c.Pull(Low, false); c.Pull(Resb, true);
    var cpu = new Dictionary<int, int> { [34] = Rwb, [37] = Phi2, [40] = Resb, [4] = High, [6] = High, [38] = High, [2] = High, [36] = High };
    for (var i = 0; i < 16; i++) cpu[i < 12 ? 9 + i : 10 + i] = A + i; for (var i = 0; i < 8; i++) cpu[33 - i] = D + i;
    c.Place(new W65C02S(), cpu);
    if (wiring == "nop") for (var i = 0; i < 8; i++) c.Pull(D + i, (0xEA >> i & 1) != 0);
    else if (wiring == "air") { }                       // data bus left in the air: every read is noise or the last byte
    else
    {
        // STX $6000 / JMP : a write with both a ROM selected at all times (fight) or not
        var rom = new byte[32768]; Array.Fill(rom, (byte)0xEA); byte[] prog = [0x8E, 0x00, 0x60, 0x8E, 0x00, 0x60, 0x4C, 0x00, 0x80]; prog.CopyTo(rom, 0); rom[0x7FFC] = 0; rom[0x7FFD] = 0x80;
        c.Place(new Memory(rom, 150, false), Mem(wiring == "two roms" || wiring == "rom" ? NotA15 : Low, Low, High));
        c.Place(new Nand(), new() { [1] = A + 15, [2] = A + 15, [4] = NotA15 });
        if (wiring == "two roms") { var r2 = new byte[32768]; for (var i = 0; i < 32768; i++) r2[i] = (byte)~rom[i]; c.Place(new Memory(r2, 150, false), Mem(NotA15, Low, High)); }
        if (wiring == "same rom twice") c.Place(new Memory((byte[])rom.Clone(), 150, false), Mem(NotA15, Low, High));
    }
    c.Leds = [.. Enumerable.Range(0, leds).Select(i => (A + i, new Analog(2, transient).Build(150, 0, [(0, 1, 220.0)], [(1, -1, 2.0, 10.0)])))];
    c.Clock(Phi2, 500); c.Compile(Nets); return c;
}
{ var a = new Analog(2, false).Build(150, 0, [(0, 1, 220)], [(1, -1, 2, 10)]); a.Drive(5); Console.WriteLine($"LED+220 on an output of 150 ohm: net {a.V(0):0.000} V, LED {a.LedAmps(0) * 1000:0.00} mA (hand: {3000.0 / 380:0.00})");
  var b = new Analog(1, false).Build(150, 0, [], [(0, -1, 2, 10)]); b.Drive(5); Console.WriteLine($"LED alone on an output of 150 ohm: net {b.V(0):0.000} V, LED {b.LedAmps(0) * 1000:0.00} mA (hand: {3000.0 / 160:0.00}); on the rails: {3000.0 / 10:0} mA"); 
  var t = new Analog(2, true).Build(150, 0, [(0, 1, 220)], [(1, -1, 2, 10)]); t.Drive(5); Console.WriteLine($"transient end: {t.V(0):0.000} V, {t.Steps} steps, {t.Solves} solves"); }
var cases = new (string, string, int, bool, bool)[] {
  ("NOP, no LED", "nop", 0, false, true), ("NOP, LED on A0, instant", "nop", 1, false, true), ("1w NOP, LED on A0, instant", "nop", 1, false, true), ("NOP, LEDs on A0-A4, instant", "nop", 5, false, true), ("NOP, LEDs on A0-A15, instant", "nop", 16, false, true),
  ("NOP, LED on A0, time steps", "nop", 1, true, true), ("NOP, LEDs on A0-A4, time steps", "nop", 5, true, true),
  ("ROM, no fight", "rom", 0, false, true), ("ROM always on (fight on writes)", "always", 0, false, true), ("two opposite ROMs, weighed", "two roms", 0, false, true), ("two opposite ROMs, not weighed", "two roms", 0, false, false), ("data bus in the air", "air", 0, false, true) };
if (args.Length > 0) cases = [cases[int.Parse(args[0])]];
// alternate the cases, median of 7 rounds of 0.2 s simulated
var speeds = cases.Select(_ => new List<double>()).ToArray(); var info = new string[cases.Length];
for (var round = 0; round < 8; round++) for (var k = 0; k < cases.Length; k++)
{
    var (name, w, l, tr, we) = cases[k]; var c = Build(w, l, tr, we, !name.StartsWith("1w")); c.PowerOn(); ((W65C02S)c.Slots.First().Chip).Load(new W65C02SRegisters((ushort)(w is "nop" or "air" ? 0 : 0x8000), 0xFF, 0, 0, 0, 0x34)); c.Run(20_000_000);
    long f0 = c.Contentions, e0 = c.Events, wv = c.Weighed, sl = c.SlowReads, ed = c.Leds.Sum(q => q.A.Edges), so = c.Leds.Sum(q => q.A.Solves); var al = GC.GetAllocatedBytesForCurrentThread(); var sw = Stopwatch.StartNew(); c.Run(220_000_000); sw.Stop(); al = GC.GetAllocatedBytesForCurrentThread() - al;
    if (round > 0) speeds[k].Add(0.2 / sw.Elapsed.TotalSeconds);
    info[k] = $"{al} B, per cycle: {(c.Events - e0) / 2e5:0.0} events, {(c.Contentions - f0) / 2e5:0.0} contended nets, {(c.SlowReads - sl) / 2e5:0.0} slow reads, {(c.Leds.Sum(q => q.A.Edges) - ed) / 2e5:0.00} LED edges, {(c.Leds.Sum(q => q.A.Solves) - so) / 2e5:0.0} solves";
}
for (var k = 0; k < cases.Length; k++) { var s = speeds[k]; s.Sort(); Console.WriteLine($"{cases[k].Item1,-34} {s[s.Count / 2],5:0.00} MHz ({s[0]:0.00}-{s[^1]:0.00})  {info[k]}"); }
