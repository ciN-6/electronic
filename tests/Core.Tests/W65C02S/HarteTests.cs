using System.Text.Json;
using Core.Parts.W65C02S;

namespace Core.Tests.W65C02S;

/// <summary>
/// Tom Harte's single-step tests of the WDC 65C02 (SingleStepTests/65x02, <c>wdc65c02/v1</c>), run against
/// the W65C02S through its pin groups: the test plays memory on the buses, and every bus cycle (address,
/// data, read or write), the final registers and the final memory must match.
/// </summary>
/// <remarks>
/// <para>Brought over from Cpu/HarteTests.cs in V1 (6502-builder, c25b817).</para>
/// Each run takes the first <see cref="SubsetPerOpcode"/> tests of each opcode. Set the environment
/// variable <c>HARTE_FULL=1</c> to run every test the data holds, after downloading all of it with
/// <c>sh tests/fetch-tests.sh full</c> (about 1 GB).
/// </remarks>
public sealed class HarteTests
{
    public const int SubsetPerOpcode = 100;

    public const string FullSuiteVariable = "HARTE_FULL";

    /// <summary>Every opcode but WAI ($CB) and STP ($DB), which halt: the suite's files for them are empty.</summary>
    public static TheoryData<int> Opcodes => new(Enumerable.Range(0, 256).Where(opcode => opcode is not (0xCB or 0xDB)));

    [Theory]
    [MemberData(nameof(Opcodes))]
    public void Every_bus_cycle_and_the_final_state_match_the_reference(int opcode)
    {
        var path = TestData.File(Path.Combine("harte", $"{opcode:x2}.json"));
        var limit = Environment.GetEnvironmentVariable(FullSuiteVariable) == "1" ? int.MaxValue : SubsetPerOpcode;
        var tests = Load(path, limit);
        Assert.NotEmpty(tests);

        var cpu = new CpuOnBus();
        var failures = new List<string>();
        foreach (var test in tests)
        {
            var failure = Run(cpu, test);
            if (failure is not null)
                failures.Add($"{test.Name}: {failure}");
        }

        Assert.True(failures.Count == 0,
            $"{failures.Count} of {tests.Count} tests fail for opcode ${opcode:X2}; the first: {failures.FirstOrDefault()}");
    }

    private static string? Run(CpuOnBus cpu, HarteTest test)
    {
        Array.Clear(cpu.Memory);
        foreach (var (address, value) in test.Initial.Ram)
            cpu.Memory[address] = (byte)value;
        cpu.Cpu.Load(test.Initial.Registers);

        for (var i = 0; i < test.Cycles.Count; i++)
        {
            cpu.Cycle();
            var cycle = cpu.Last;
            var want = test.Cycles[i];
            if (cycle.Address != want.Address || cycle.Data != want.Data || cycle.Write != want.Write)
                return $"cycle {i + 1}: got {cycle} want {want}";
        }

        if (cpu.Cpu.Registers != test.Final.Registers)
            return $"registers: got {cpu.Cpu.Registers} want {test.Final.Registers}";

        foreach (var (address, value) in test.Final.Ram)
        {
            if (cpu.Memory[address] != value)
                return $"ram[${address:X4}]: got ${cpu.Memory[address]:X2} want ${value:X2}";
        }

        return null;
    }

    /// <summary>The tests of one file, one per line; a line cut off at the end of a partial download is dropped.</summary>
    private static List<HarteTest> Load(string path, int limit)
    {
        var tests = new List<HarteTest>();
        foreach (var line in File.ReadLines(path))
        {
            if (tests.Count >= limit) break;
            var text = line.Trim();
            if (!text.StartsWith('{')) continue;
            if (text.EndsWith(',')) text = text[..^1];

            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(text);
            }
            catch (JsonException)
            {
                continue;
            }

            using (document)
                tests.Add(HarteTest.From(document.RootElement));
        }
        return tests;
    }

    private sealed record HarteTest(string Name, HarteState Initial, HarteState Final, List<BusCycle> Cycles)
    {
        public static HarteTest From(JsonElement json)
        {
            var cycles = new List<BusCycle>();
            foreach (var cycle in json.GetProperty("cycles").EnumerateArray())
            {
                cycles.Add(new BusCycle(
                    cycle[0].GetInt32(),
                    cycle[1].GetInt32(),
                    cycle[2].GetString() == "write"));
            }

            return new HarteTest(
                json.GetProperty("name").GetString()!,
                HarteState.From(json.GetProperty("initial")),
                HarteState.From(json.GetProperty("final")),
                cycles);
        }
    }

    private sealed record HarteState(W65C02SRegisters Registers, List<(int Address, int Value)> Ram)
    {
        public static HarteState From(JsonElement json)
        {
            var ram = new List<(int, int)>();
            foreach (var entry in json.GetProperty("ram").EnumerateArray())
                ram.Add((entry[0].GetInt32(), entry[1].GetInt32()));

            return new HarteState(
                new W65C02SRegisters(
                    (ushort)json.GetProperty("pc").GetInt32(),
                    (byte)json.GetProperty("s").GetInt32(),
                    (byte)json.GetProperty("a").GetInt32(),
                    (byte)json.GetProperty("x").GetInt32(),
                    (byte)json.GetProperty("y").GetInt32(),
                    (byte)json.GetProperty("p").GetInt32()),
                ram);
        }
    }
}
