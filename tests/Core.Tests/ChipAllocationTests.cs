using Core.Parts.ClockModule;
using Core.Tests.W65C02S;
using Electronic.Contract.Testing;

namespace Core.Tests;

/// <summary>The chips of <c>core</c> allocate nothing while they run, seen through the part test bench.</summary>
public sealed class ChipAllocationTests
{
    [Fact]
    public void The_processor_allocates_nothing()
    {
        var cpu = new CpuOnBench().PowerOn();
        Array.Fill(cpu.Memory, (byte)0x91); // STA ($91),Y: reads and writes, over and over.
        var (phi2, data) = (cpu.Numbers["PHI2"], Enumerable.Range(0, 8).Select(bit => cpu.Numbers["D" + bit]).ToArray());

        void Run()
        {
            for (var i = 0; i < 1000; i++)
            {
                cpu.Bench.Drive(phi2, 1);
                cpu.Bench.Advance(CpuOnBench.HalfCycle);
                cpu.Bench.Drive(data, 0x91);
                cpu.Bench.Drive(phi2, 0);
                cpu.Bench.Advance(CpuOnBench.HalfCycle);
                cpu.Bench.Release(data);
            }
        }

        Assert.Equal(0, Allocated(Run));
    }

    [Fact]
    public void The_clock_module_allocates_nothing()
    {
        var bench = new ChipTestBench(new ClockModuleChip(), CoreParts.Data("clock-module").Electrical, seed: 1, 8, 0, 0);

        void Run()
        {
            for (var i = 0; i < 100; i++)
            {
                bench.Advance(3_000_000);
                bench.SetControl(ClockModuleChip.Step, i & 1);
                bench.SetControl(ClockModuleChip.StepMode, i >> 1 & 1);
            }
        }

        Assert.Equal(0, Allocated(Run));
    }

    // Run once before counting: the first time pays for what the runtime makes once.
    private static long Allocated(Action run)
    {
        run();
        var before = GC.GetAllocatedBytesForCurrentThread();
        run();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
