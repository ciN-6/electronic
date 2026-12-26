using System.Diagnostics;
using System.Globalization;
using Electronic.Integration.Tests;

// How fast the program runs the build of the first slice: a W65C02S reading NOP with three LEDs on A0 to A2, clocked at
// 1 MHz, through the logic loop, as on the logic thread, the trial tech's validation judging it all along. It passes at
// 1 MHz or more (ADR-0028).
#if DEBUG
Console.Error.WriteLine("Speed is measured on a Release build: add -c Release.");
return 1;
#else
const int runs = 7;
var measured = TimeSpan.FromSeconds(2);

var run = NopRun.Judged(FastClock.Copy, out var career);
run.Switch(on: true);
// Long enough for the runtime to have optimised the loop.
run.Advance(TimeSpan.FromSeconds(3));

var speeds = new double[runs];
for (var i = 0; i < runs; i++)
{
    var watch = Stopwatch.StartNew();
    run.Advance(measured);
    // The clock makes 1 million cycles for each simulated second.
    speeds[i] = measured / watch.Elapsed;
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  run {i + 1}: {speeds[i]:0.00} MHz"));
}

if (career.Raised == 0)
{
    Console.Error.WriteLine("The validation did not run.");
    return 1;
}

Array.Sort(speeds);
var median = speeds[runs / 2];
Console.WriteLine(string.Create(
    CultureInfo.InvariantCulture,
    $"Hard-wired NOP, three LEDs, judged: {median:0.00} MHz (median of {runs}). {(median >= 1 ? "It passes: 1 MHz or more." : "Too slow: 1 MHz is needed.")}"));
return 0;
#endif
