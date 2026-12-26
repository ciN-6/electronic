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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_loop_allocates_nothing_with_the_validation_running(bool at1MHz)
    {
        Allocated();

        Assert.Equal(0, Allocated());

        long Allocated()
        {
            var run = NopRun.Judged(at1MHz ? FastClock.Copy : NopBuild.ClockModule, out var career);
            if (!at1MHz)
                run.Set("clock", 0, 8);
            run.Switch(on: true);
            run.Advance(TimeSpan.FromMilliseconds(20));
            run.Look();
            var (observed, raised, heard) = (career.Observed, career.Raised, career.AllocatedWhenHeard);
            var before = GC.GetAllocatedBytesForCurrentThread();
            run.Advance(at1MHz ? TimeSpan.FromMilliseconds(100) : TimeSpan.FromSeconds(4));
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            // The judge did see the count, and the rules heard of it.
            Assert.True(career.Observed > observed && career.Raised > raised);
            // Publishing the trial, between two slices, is what allocates, and no more than that: well under 1 KiB each
            // time, where working the whole state out again takes over 10 KiB.
            var published = career.AllocatedWhenHeard - heard;
            Assert.InRange(published, 0, (career.Raised - raised) * 1024L);
            return allocated - published;
        }
    }
}
