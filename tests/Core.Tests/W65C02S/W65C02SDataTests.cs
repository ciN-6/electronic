using Core.Parts.W65C02S;
using Electronic.Contract;
using Electronic.Contract.Electrical;

namespace Core.Tests.W65C02S;

/// <remarks>Brought over from Cpu/W65C02SDataTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class W65C02SDataTests
{
    private static PartData Data => CoreParts.Data("w65c02s");

    [Fact]
    public void The_W65C02S_is_a_wide_40_pin_DIP_at_8_fed_from_1_71_to_5_25_V()
    {
        Assert.Equal(new DipPackage(40, DipWidth.Wide), Data.Package);
        Assert.Equal([new(PartData.StandardGradeId, 8.00m)], Data.Grades);
        Assert.Equal(new ChipPowerData(1.71, 5.25), Data.Electrical.Power);
        Assert.All(Data.Electrical.Pins.Where(pin => pin.Kind == PinKind.Output), pin => Assert.Equal(50, pin.OutputOhms));
        Assert.IsType<W65C02SChip>(new W65C02SPart().CreateChip());
    }

    [Fact]
    public void Its_pins_follow_the_datasheet()
    {
        // The pinout of the W65C02S datasheet.
        string[] names =
        [
            "VPB", "RDY", "PHI1O", "IRQB", "MLB", "NMIB", "SYNC", "VDD",
            "A0", "A1", "A2", "A3", "A4", "A5", "A6", "A7", "A8", "A9", "A10", "A11",
            "VSS", "A12", "A13", "A14", "A15",
            "D7", "D6", "D5", "D4", "D3", "D2", "D1", "D0",
            "RWB", "NC", "BE", "PHI2", "SOB", "PHI2O", "RESB",
        ];

        Assert.Equal(names, Data.Pins.Select(pin => pin.Name));
    }

    [Theory]
    [InlineData("RDY", PinKind.Input)]
    [InlineData("IRQB", PinKind.Input)]
    [InlineData("NMIB", PinKind.Input)]
    [InlineData("BE", PinKind.Input)]
    [InlineData("PHI2", PinKind.Input)]
    [InlineData("SOB", PinKind.Input)]
    [InlineData("RESB", PinKind.Input)]
    [InlineData("VPB", PinKind.Output)]
    [InlineData("PHI1O", PinKind.Output)]
    [InlineData("MLB", PinKind.Output)]
    [InlineData("SYNC", PinKind.Output)]
    [InlineData("PHI2O", PinKind.Output)]
    [InlineData("A0", PinKind.Output)]
    [InlineData("A15", PinKind.Output)]
    [InlineData("RWB", PinKind.Output)]
    [InlineData("D0", PinKind.Output)]
    [InlineData("D7", PinKind.Output)]
    [InlineData("VDD", PinKind.Power)]
    [InlineData("VSS", PinKind.Ground)]
    [InlineData("NC", PinKind.Passive)]
    public void Each_pin_has_its_kind(string name, PinKind kind)
    {
        var number = Data.Pins.Single(pin => pin.Name == name).Number;

        Assert.Equal(kind, Data.Electrical.Pins[number - 1].Kind);
    }

    [Fact]
    public void The_datasheet_defines_212_opcodes()
    {
        Assert.Equal(256, W65C02SOpcodes.Table.Length);
        Assert.Equal(212, W65C02SOpcodes.Table.Count(opcode => opcode.Mnemonic is not null));
    }

    // Entries checked against the W65C02S datasheet's instruction tables.
    [Theory]
    [InlineData(0xEA, "NOP", "Implied", 1, 2)]
    [InlineData(0xA9, "LDA", "Immediate", 2, 2)]
    [InlineData(0xAD, "LDA", "Absolute", 3, 4)]
    [InlineData(0xB1, "LDA", "ZeroPageIndirectY", 2, 5)]
    [InlineData(0xB2, "LDA", "ZeroPageIndirect", 2, 5)]
    [InlineData(0x8D, "STA", "Absolute", 3, 4)]
    [InlineData(0x9D, "STA", "AbsoluteX", 3, 5)]
    [InlineData(0x9C, "STZ", "Absolute", 3, 4)]
    [InlineData(0xFE, "INC", "AbsoluteX", 3, 7)]
    [InlineData(0x1A, "INC", "Accumulator", 1, 2)]
    [InlineData(0x4C, "JMP", "Absolute", 3, 3)]
    [InlineData(0x6C, "JMP", "AbsoluteIndirect", 3, 6)]
    [InlineData(0x7C, "JMP", "AbsoluteXIndirect", 3, 6)]
    [InlineData(0x20, "JSR", "Absolute", 3, 6)]
    [InlineData(0x60, "RTS", "Stack", 1, 6)]
    [InlineData(0x40, "RTI", "Stack", 1, 6)]
    [InlineData(0x00, "BRK", "Stack", 2, 7)]
    [InlineData(0x48, "PHA", "Stack", 1, 3)]
    [InlineData(0x68, "PLA", "Stack", 1, 4)]
    [InlineData(0xD0, "BNE", "Relative", 2, 2)]
    [InlineData(0x80, "BRA", "Relative", 2, 3)]
    [InlineData(0x0F, "BBR0", "ZeroPageRelative", 3, 5)]
    [InlineData(0xFF, "BBS7", "ZeroPageRelative", 3, 5)]
    [InlineData(0x87, "SMB0", "ZeroPage", 2, 5)]
    [InlineData(0x04, "TSB", "ZeroPage", 2, 5)]
    [InlineData(0x89, "BIT", "Immediate", 2, 2)]
    [InlineData(0xCB, "WAI", "Implied", 1, 3)]
    [InlineData(0xDB, "STP", "Implied", 1, 3)]
    [InlineData(0x03, null, "Implied", 1, 1)]
    [InlineData(0x02, null, "Immediate", 2, 2)]
    public void An_entry_matches_the_datasheet(int code, string? mnemonic, string mode, int bytes, int cycles)
    {
        var entry = W65C02SOpcodes.Table[code];
        Assert.Equal((mnemonic, mode, bytes, cycles), (entry.Mnemonic, entry.Mode.ToString(), entry.Bytes, entry.Cycles));
    }
}
