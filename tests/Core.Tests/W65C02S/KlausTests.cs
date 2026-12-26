namespace Core.Tests.W65C02S;

/// <summary>
/// Klaus Dormann's functional test images (Klaus2m5/6502_65C02_functional_tests, prebuilt <c>bin_files</c>)
/// run on the W65C02S through its pins. Each image loops on itself (<c>jmp *</c>) when it finishes: at its
/// success address if every check passed, anywhere else on the first check that failed.
/// </summary>
/// <remarks>
/// <para>Brought over from Cpu/KlausTests.cs in V1 (6502-builder, c25b817).</para>
/// About a hundred million cycles each, so the memory is played by <see cref="CpuOnBus"/>, which serves
/// the chip's pins with nothing else on the buses, rather than by the part test bench. The images start
/// at $0400: the reset vector is pointed there, and the CPU is started by its reset sequence. The two
/// images are in two classes so that they run in parallel.
/// </remarks>
internal static class Klaus
{
    private const long MaxCycles = 200_000_000;

    public static void Run(string image, int success)
    {
        var bus = new CpuOnBus();
        File.ReadAllBytes(TestData.File(Path.Combine("klaus", image))).AsSpan(0, 0x10000).CopyTo(bus.Memory);
        bus.Memory[0xFFFC] = 0x00;
        bus.Memory[0xFFFD] = 0x04;
        bus.Reset();

        var previousFetch = -1;
        for (long cycle = 0; cycle < MaxCycles; cycle++)
        {
            var seen = bus.Cycle();
            if (seen < 0x10000) continue;

            var fetch = seen & 0xFFFF;
            if (fetch == previousFetch)
            {
                Assert.True(fetch == success,
                    $"{image} trapped at ${fetch:X4} after {cycle:N0} cycles, not at the success address ${success:X4}: "
                    + $"look the address up in the image's listing. Registers: {bus.Cpu.Registers}");
                return;
            }
            previousFetch = fetch;
        }

        Assert.Fail($"{image} still running after {MaxCycles:N0} cycles.");
    }
}

public sealed class KlausFunctionalTests
{
    [Fact]
    public void The_6502_functional_test_reaches_its_success_address() =>
        Klaus.Run("6502_functional_test.bin", 0x3469);
}

public sealed class KlausExtendedOpcodesTests
{
    [Fact]
    public void The_65C02_extended_opcodes_test_reaches_its_success_address() =>
        Klaus.Run("65C02_extended_opcodes_test.bin", 0x24F1);
}
