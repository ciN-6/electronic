using System.Collections.Immutable;

namespace Core.Parts.W65C02S;

/// <summary>The opcode table of the W65C02S: for each byte value, what the processor does with it.</summary>
/// <remarks>
/// <para>
/// Frozen data, from the W65C02S datasheet, which the Harte and Klaus Dormann suites check. Cycles are those of the
/// shortest path (no page crossed, no branch taken, binary mode). The 44 opcodes the datasheet leaves undefined have no
/// mnemonic: the W65C02S runs them as no-operations of the bytes and cycles given. BRK moves the program counter two bytes
/// on: the byte after it is skipped.
/// </para>
/// <para>Brought over from W65C02SOpcodes.cs in V1 (6502-builder, c25b817).</para>
/// </remarks>
internal static class W65C02SOpcodes
{
    public static ImmutableArray<OpcodeData> Table { get; } =
    [
        new("BRK", AddressingMode.Stack, 2, 7), // $00
        new("ORA", AddressingMode.ZeroPageXIndirect, 2, 6), // $01
        new(null, AddressingMode.Immediate, 2, 2), // $02
        new(null, AddressingMode.Implied, 1, 1), // $03
        new("TSB", AddressingMode.ZeroPage, 2, 5), // $04
        new("ORA", AddressingMode.ZeroPage, 2, 3), // $05
        new("ASL", AddressingMode.ZeroPage, 2, 5), // $06
        new("RMB0", AddressingMode.ZeroPage, 2, 5), // $07
        new("PHP", AddressingMode.Stack, 1, 3), // $08
        new("ORA", AddressingMode.Immediate, 2, 2), // $09
        new("ASL", AddressingMode.Accumulator, 1, 2), // $0A
        new(null, AddressingMode.Implied, 1, 1), // $0B
        new("TSB", AddressingMode.Absolute, 3, 6), // $0C
        new("ORA", AddressingMode.Absolute, 3, 4), // $0D
        new("ASL", AddressingMode.Absolute, 3, 6), // $0E
        new("BBR0", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $0F
        new("BPL", AddressingMode.Relative, 2, 2, PageCrossedCycles: 1, BranchTakenCycles: 1), // $10
        new("ORA", AddressingMode.ZeroPageIndirectY, 2, 5, PageCrossedCycles: 1), // $11
        new("ORA", AddressingMode.ZeroPageIndirect, 2, 5), // $12
        new(null, AddressingMode.Implied, 1, 1), // $13
        new("TRB", AddressingMode.ZeroPage, 2, 5), // $14
        new("ORA", AddressingMode.ZeroPageX, 2, 4), // $15
        new("ASL", AddressingMode.ZeroPageX, 2, 6), // $16
        new("RMB1", AddressingMode.ZeroPage, 2, 5), // $17
        new("CLC", AddressingMode.Implied, 1, 2), // $18
        new("ORA", AddressingMode.AbsoluteY, 3, 4, PageCrossedCycles: 1), // $19
        new("INC", AddressingMode.Accumulator, 1, 2), // $1A
        new(null, AddressingMode.Implied, 1, 1), // $1B
        new("TRB", AddressingMode.Absolute, 3, 6), // $1C
        new("ORA", AddressingMode.AbsoluteX, 3, 4, PageCrossedCycles: 1), // $1D
        new("ASL", AddressingMode.AbsoluteX, 3, 6, PageCrossedCycles: 1), // $1E
        new("BBR1", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $1F
        new("JSR", AddressingMode.Absolute, 3, 6), // $20
        new("AND", AddressingMode.ZeroPageXIndirect, 2, 6), // $21
        new(null, AddressingMode.Immediate, 2, 2), // $22
        new(null, AddressingMode.Implied, 1, 1), // $23
        new("BIT", AddressingMode.ZeroPage, 2, 3), // $24
        new("AND", AddressingMode.ZeroPage, 2, 3), // $25
        new("ROL", AddressingMode.ZeroPage, 2, 5), // $26
        new("RMB2", AddressingMode.ZeroPage, 2, 5), // $27
        new("PLP", AddressingMode.Stack, 1, 4), // $28
        new("AND", AddressingMode.Immediate, 2, 2), // $29
        new("ROL", AddressingMode.Accumulator, 1, 2), // $2A
        new(null, AddressingMode.Implied, 1, 1), // $2B
        new("BIT", AddressingMode.Absolute, 3, 4), // $2C
        new("AND", AddressingMode.Absolute, 3, 4), // $2D
        new("ROL", AddressingMode.Absolute, 3, 6), // $2E
        new("BBR2", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $2F
        new("BMI", AddressingMode.Relative, 2, 2, PageCrossedCycles: 1, BranchTakenCycles: 1), // $30
        new("AND", AddressingMode.ZeroPageIndirectY, 2, 5, PageCrossedCycles: 1), // $31
        new("AND", AddressingMode.ZeroPageIndirect, 2, 5), // $32
        new(null, AddressingMode.Implied, 1, 1), // $33
        new("BIT", AddressingMode.ZeroPageX, 2, 4), // $34
        new("AND", AddressingMode.ZeroPageX, 2, 4), // $35
        new("ROL", AddressingMode.ZeroPageX, 2, 6), // $36
        new("RMB3", AddressingMode.ZeroPage, 2, 5), // $37
        new("SEC", AddressingMode.Implied, 1, 2), // $38
        new("AND", AddressingMode.AbsoluteY, 3, 4, PageCrossedCycles: 1), // $39
        new("DEC", AddressingMode.Accumulator, 1, 2), // $3A
        new(null, AddressingMode.Implied, 1, 1), // $3B
        new("BIT", AddressingMode.AbsoluteX, 3, 4, PageCrossedCycles: 1), // $3C
        new("AND", AddressingMode.AbsoluteX, 3, 4, PageCrossedCycles: 1), // $3D
        new("ROL", AddressingMode.AbsoluteX, 3, 6, PageCrossedCycles: 1), // $3E
        new("BBR3", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $3F
        new("RTI", AddressingMode.Stack, 1, 6), // $40
        new("EOR", AddressingMode.ZeroPageXIndirect, 2, 6), // $41
        new(null, AddressingMode.Immediate, 2, 2), // $42
        new(null, AddressingMode.Implied, 1, 1), // $43
        new(null, AddressingMode.ZeroPage, 2, 3), // $44
        new("EOR", AddressingMode.ZeroPage, 2, 3), // $45
        new("LSR", AddressingMode.ZeroPage, 2, 5), // $46
        new("RMB4", AddressingMode.ZeroPage, 2, 5), // $47
        new("PHA", AddressingMode.Stack, 1, 3), // $48
        new("EOR", AddressingMode.Immediate, 2, 2), // $49
        new("LSR", AddressingMode.Accumulator, 1, 2), // $4A
        new(null, AddressingMode.Implied, 1, 1), // $4B
        new("JMP", AddressingMode.Absolute, 3, 3), // $4C
        new("EOR", AddressingMode.Absolute, 3, 4), // $4D
        new("LSR", AddressingMode.Absolute, 3, 6), // $4E
        new("BBR4", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $4F
        new("BVC", AddressingMode.Relative, 2, 2, PageCrossedCycles: 1, BranchTakenCycles: 1), // $50
        new("EOR", AddressingMode.ZeroPageIndirectY, 2, 5, PageCrossedCycles: 1), // $51
        new("EOR", AddressingMode.ZeroPageIndirect, 2, 5), // $52
        new(null, AddressingMode.Implied, 1, 1), // $53
        new(null, AddressingMode.ZeroPageX, 2, 4), // $54
        new("EOR", AddressingMode.ZeroPageX, 2, 4), // $55
        new("LSR", AddressingMode.ZeroPageX, 2, 6), // $56
        new("RMB5", AddressingMode.ZeroPage, 2, 5), // $57
        new("CLI", AddressingMode.Implied, 1, 2), // $58
        new("EOR", AddressingMode.AbsoluteY, 3, 4, PageCrossedCycles: 1), // $59
        new("PHY", AddressingMode.Stack, 1, 3), // $5A
        new(null, AddressingMode.Implied, 1, 1), // $5B
        new(null, AddressingMode.Absolute, 3, 4), // $5C
        new("EOR", AddressingMode.AbsoluteX, 3, 4, PageCrossedCycles: 1), // $5D
        new("LSR", AddressingMode.AbsoluteX, 3, 6, PageCrossedCycles: 1), // $5E
        new("BBR5", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $5F
        new("RTS", AddressingMode.Stack, 1, 6), // $60
        new("ADC", AddressingMode.ZeroPageXIndirect, 2, 6), // $61
        new(null, AddressingMode.Immediate, 2, 2), // $62
        new(null, AddressingMode.Implied, 1, 1), // $63
        new("STZ", AddressingMode.ZeroPage, 2, 3), // $64
        new("ADC", AddressingMode.ZeroPage, 2, 3), // $65
        new("ROR", AddressingMode.ZeroPage, 2, 5), // $66
        new("RMB6", AddressingMode.ZeroPage, 2, 5), // $67
        new("PLA", AddressingMode.Stack, 1, 4), // $68
        new("ADC", AddressingMode.Immediate, 2, 2), // $69
        new("ROR", AddressingMode.Accumulator, 1, 2), // $6A
        new(null, AddressingMode.Implied, 1, 1), // $6B
        new("JMP", AddressingMode.AbsoluteIndirect, 3, 6), // $6C
        new("ADC", AddressingMode.Absolute, 3, 4), // $6D
        new("ROR", AddressingMode.Absolute, 3, 6), // $6E
        new("BBR6", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $6F
        new("BVS", AddressingMode.Relative, 2, 2, PageCrossedCycles: 1, BranchTakenCycles: 1), // $70
        new("ADC", AddressingMode.ZeroPageIndirectY, 2, 5, PageCrossedCycles: 1), // $71
        new("ADC", AddressingMode.ZeroPageIndirect, 2, 5), // $72
        new(null, AddressingMode.Implied, 1, 1), // $73
        new("STZ", AddressingMode.ZeroPageX, 2, 4), // $74
        new("ADC", AddressingMode.ZeroPageX, 2, 4), // $75
        new("ROR", AddressingMode.ZeroPageX, 2, 6), // $76
        new("RMB7", AddressingMode.ZeroPage, 2, 5), // $77
        new("SEI", AddressingMode.Implied, 1, 2), // $78
        new("ADC", AddressingMode.AbsoluteY, 3, 4, PageCrossedCycles: 1), // $79
        new("PLY", AddressingMode.Stack, 1, 4), // $7A
        new(null, AddressingMode.Implied, 1, 1), // $7B
        new("JMP", AddressingMode.AbsoluteXIndirect, 3, 6), // $7C
        new("ADC", AddressingMode.AbsoluteX, 3, 4, PageCrossedCycles: 1), // $7D
        new("ROR", AddressingMode.AbsoluteX, 3, 6, PageCrossedCycles: 1), // $7E
        new("BBR7", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $7F
        new("BRA", AddressingMode.Relative, 2, 3, PageCrossedCycles: 1), // $80
        new("STA", AddressingMode.ZeroPageXIndirect, 2, 6), // $81
        new(null, AddressingMode.Immediate, 2, 2), // $82
        new(null, AddressingMode.Implied, 1, 1), // $83
        new("STY", AddressingMode.ZeroPage, 2, 3), // $84
        new("STA", AddressingMode.ZeroPage, 2, 3), // $85
        new("STX", AddressingMode.ZeroPage, 2, 3), // $86
        new("SMB0", AddressingMode.ZeroPage, 2, 5), // $87
        new("DEY", AddressingMode.Implied, 1, 2), // $88
        new("BIT", AddressingMode.Immediate, 2, 2), // $89
        new("TXA", AddressingMode.Implied, 1, 2), // $8A
        new(null, AddressingMode.Implied, 1, 1), // $8B
        new("STY", AddressingMode.Absolute, 3, 4), // $8C
        new("STA", AddressingMode.Absolute, 3, 4), // $8D
        new("STX", AddressingMode.Absolute, 3, 4), // $8E
        new("BBS0", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $8F
        new("BCC", AddressingMode.Relative, 2, 2, PageCrossedCycles: 1, BranchTakenCycles: 1), // $90
        new("STA", AddressingMode.ZeroPageIndirectY, 2, 6), // $91
        new("STA", AddressingMode.ZeroPageIndirect, 2, 5), // $92
        new(null, AddressingMode.Implied, 1, 1), // $93
        new("STY", AddressingMode.ZeroPageX, 2, 4), // $94
        new("STA", AddressingMode.ZeroPageX, 2, 4), // $95
        new("STX", AddressingMode.ZeroPageY, 2, 4), // $96
        new("SMB1", AddressingMode.ZeroPage, 2, 5), // $97
        new("TYA", AddressingMode.Implied, 1, 2), // $98
        new("STA", AddressingMode.AbsoluteY, 3, 5), // $99
        new("TXS", AddressingMode.Implied, 1, 2), // $9A
        new(null, AddressingMode.Implied, 1, 1), // $9B
        new("STZ", AddressingMode.Absolute, 3, 4), // $9C
        new("STA", AddressingMode.AbsoluteX, 3, 5), // $9D
        new("STZ", AddressingMode.AbsoluteX, 3, 5), // $9E
        new("BBS1", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $9F
        new("LDY", AddressingMode.Immediate, 2, 2), // $A0
        new("LDA", AddressingMode.ZeroPageXIndirect, 2, 6), // $A1
        new("LDX", AddressingMode.Immediate, 2, 2), // $A2
        new(null, AddressingMode.Implied, 1, 1), // $A3
        new("LDY", AddressingMode.ZeroPage, 2, 3), // $A4
        new("LDA", AddressingMode.ZeroPage, 2, 3), // $A5
        new("LDX", AddressingMode.ZeroPage, 2, 3), // $A6
        new("SMB2", AddressingMode.ZeroPage, 2, 5), // $A7
        new("TAY", AddressingMode.Implied, 1, 2), // $A8
        new("LDA", AddressingMode.Immediate, 2, 2), // $A9
        new("TAX", AddressingMode.Implied, 1, 2), // $AA
        new(null, AddressingMode.Implied, 1, 1), // $AB
        new("LDY", AddressingMode.Absolute, 3, 4), // $AC
        new("LDA", AddressingMode.Absolute, 3, 4), // $AD
        new("LDX", AddressingMode.Absolute, 3, 4), // $AE
        new("BBS2", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $AF
        new("BCS", AddressingMode.Relative, 2, 2, PageCrossedCycles: 1, BranchTakenCycles: 1), // $B0
        new("LDA", AddressingMode.ZeroPageIndirectY, 2, 5, PageCrossedCycles: 1), // $B1
        new("LDA", AddressingMode.ZeroPageIndirect, 2, 5), // $B2
        new(null, AddressingMode.Implied, 1, 1), // $B3
        new("LDY", AddressingMode.ZeroPageX, 2, 4), // $B4
        new("LDA", AddressingMode.ZeroPageX, 2, 4), // $B5
        new("LDX", AddressingMode.ZeroPageY, 2, 4), // $B6
        new("SMB3", AddressingMode.ZeroPage, 2, 5), // $B7
        new("CLV", AddressingMode.Implied, 1, 2), // $B8
        new("LDA", AddressingMode.AbsoluteY, 3, 4, PageCrossedCycles: 1), // $B9
        new("TSX", AddressingMode.Implied, 1, 2), // $BA
        new(null, AddressingMode.Implied, 1, 1), // $BB
        new("LDY", AddressingMode.AbsoluteX, 3, 4, PageCrossedCycles: 1), // $BC
        new("LDA", AddressingMode.AbsoluteX, 3, 4, PageCrossedCycles: 1), // $BD
        new("LDX", AddressingMode.AbsoluteY, 3, 4, PageCrossedCycles: 1), // $BE
        new("BBS3", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $BF
        new("CPY", AddressingMode.Immediate, 2, 2), // $C0
        new("CMP", AddressingMode.ZeroPageXIndirect, 2, 6), // $C1
        new(null, AddressingMode.Immediate, 2, 2), // $C2
        new(null, AddressingMode.Implied, 1, 1), // $C3
        new("CPY", AddressingMode.ZeroPage, 2, 3), // $C4
        new("CMP", AddressingMode.ZeroPage, 2, 3), // $C5
        new("DEC", AddressingMode.ZeroPage, 2, 5), // $C6
        new("SMB4", AddressingMode.ZeroPage, 2, 5), // $C7
        new("INY", AddressingMode.Implied, 1, 2), // $C8
        new("CMP", AddressingMode.Immediate, 2, 2), // $C9
        new("DEX", AddressingMode.Implied, 1, 2), // $CA
        new("WAI", AddressingMode.Implied, 1, 3), // $CB
        new("CPY", AddressingMode.Absolute, 3, 4), // $CC
        new("CMP", AddressingMode.Absolute, 3, 4), // $CD
        new("DEC", AddressingMode.Absolute, 3, 6), // $CE
        new("BBS4", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $CF
        new("BNE", AddressingMode.Relative, 2, 2, PageCrossedCycles: 1, BranchTakenCycles: 1), // $D0
        new("CMP", AddressingMode.ZeroPageIndirectY, 2, 5, PageCrossedCycles: 1), // $D1
        new("CMP", AddressingMode.ZeroPageIndirect, 2, 5), // $D2
        new(null, AddressingMode.Implied, 1, 1), // $D3
        new(null, AddressingMode.ZeroPageX, 2, 4), // $D4
        new("CMP", AddressingMode.ZeroPageX, 2, 4), // $D5
        new("DEC", AddressingMode.ZeroPageX, 2, 6), // $D6
        new("SMB5", AddressingMode.ZeroPage, 2, 5), // $D7
        new("CLD", AddressingMode.Implied, 1, 2), // $D8
        new("CMP", AddressingMode.AbsoluteY, 3, 4, PageCrossedCycles: 1), // $D9
        new("PHX", AddressingMode.Stack, 1, 3), // $DA
        new("STP", AddressingMode.Implied, 1, 3), // $DB
        new(null, AddressingMode.Absolute, 3, 4), // $DC
        new("CMP", AddressingMode.AbsoluteX, 3, 4, PageCrossedCycles: 1), // $DD
        new("DEC", AddressingMode.AbsoluteX, 3, 7), // $DE
        new("BBS5", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $DF
        new("CPX", AddressingMode.Immediate, 2, 2), // $E0
        new("SBC", AddressingMode.ZeroPageXIndirect, 2, 6), // $E1
        new(null, AddressingMode.Immediate, 2, 2), // $E2
        new(null, AddressingMode.Implied, 1, 1), // $E3
        new("CPX", AddressingMode.ZeroPage, 2, 3), // $E4
        new("SBC", AddressingMode.ZeroPage, 2, 3), // $E5
        new("INC", AddressingMode.ZeroPage, 2, 5), // $E6
        new("SMB6", AddressingMode.ZeroPage, 2, 5), // $E7
        new("INX", AddressingMode.Implied, 1, 2), // $E8
        new("SBC", AddressingMode.Immediate, 2, 2), // $E9
        new("NOP", AddressingMode.Implied, 1, 2), // $EA
        new(null, AddressingMode.Implied, 1, 1), // $EB
        new("CPX", AddressingMode.Absolute, 3, 4), // $EC
        new("SBC", AddressingMode.Absolute, 3, 4), // $ED
        new("INC", AddressingMode.Absolute, 3, 6), // $EE
        new("BBS6", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1), // $EF
        new("BEQ", AddressingMode.Relative, 2, 2, PageCrossedCycles: 1, BranchTakenCycles: 1), // $F0
        new("SBC", AddressingMode.ZeroPageIndirectY, 2, 5, PageCrossedCycles: 1), // $F1
        new("SBC", AddressingMode.ZeroPageIndirect, 2, 5), // $F2
        new(null, AddressingMode.Implied, 1, 1), // $F3
        new(null, AddressingMode.ZeroPageX, 2, 4), // $F4
        new("SBC", AddressingMode.ZeroPageX, 2, 4), // $F5
        new("INC", AddressingMode.ZeroPageX, 2, 6), // $F6
        new("SMB7", AddressingMode.ZeroPage, 2, 5), // $F7
        new("SED", AddressingMode.Implied, 1, 2), // $F8
        new("SBC", AddressingMode.AbsoluteY, 3, 4, PageCrossedCycles: 1), // $F9
        new("PLX", AddressingMode.Stack, 1, 4), // $FA
        new(null, AddressingMode.Implied, 1, 1), // $FB
        new(null, AddressingMode.Absolute, 3, 4), // $FC
        new("SBC", AddressingMode.AbsoluteX, 3, 4, PageCrossedCycles: 1), // $FD
        new("INC", AddressingMode.AbsoluteX, 3, 7), // $FE
        new("BBS7", AddressingMode.ZeroPageRelative, 3, 5, PageCrossedCycles: 1, BranchTakenCycles: 1) // $FF
    ];
}
