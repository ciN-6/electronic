using Electronic.Contract;
using Electronic.Integration.Tests;

namespace Electronic.Allocation.Tests;

/// <summary>The loop of the program, engine and host, on the build of the first slice with the real <c>core</c>.</summary>
public sealed class NopBuildAllocationTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    // A playthrough with a file, in the two minutes between two saves.
    [InlineData(false, true, false)]
    // An observer on the three LEDs, which raises nothing.
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    public void The_hard_wired_NOP_with_its_three_LEDs(bool at1MHz, bool saved, bool watched)
    {
        // Run twice: the first time pays for what the runtime makes once.
        Allocated();

        Assert.Equal(0, Allocated());

        long Allocated()
        {
            var clock = at1MHz ? FastClock.Copy : NopBuild.ClockModule;
            var watch = watched ? new LedWatch() : null;
            var run = watch is not null ? NopRun.Ruled(watch, clock) : saved ? NopRun.Saved() : new NopRun(clock);
            if (!at1MHz)
                run.Set("clock", 0, 8);
            run.Switch(on: true);
            run.Advance(TimeSpan.FromMilliseconds(20));
            run.Look();
            var observed = watch?.Observed;
            var before = GC.GetAllocatedBytesForCurrentThread();
            run.Advance(at1MHz ? TimeSpan.FromMilliseconds(100) : TimeSpan.FromSeconds(4));
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            // It did run.
            Assert.All(run.Look().Run!.Elements.Values, elements => Assert.True(elements[0].Brightness > 0.3));
            Assert.True(watch is null || watch.Observed > observed);
            return allocated;
        }
    }
}
