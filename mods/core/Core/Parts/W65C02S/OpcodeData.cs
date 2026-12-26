namespace Core.Parts.W65C02S;

/// <summary>What a processor does with one opcode.</summary>
/// <param name="Mnemonic">In capitals, or null for an opcode the datasheet leaves undefined.</param>
/// <param name="Mode">How the instruction finds its operand.</param>
/// <param name="Bytes">How far the program counter moves past the instruction, opcode included.</param>
/// <param name="Cycles">The clock cycles it takes on its shortest path.</param>
/// <param name="PageCrossedCycles">The cycles added when the address it reaches is in another page.</param>
/// <param name="BranchTakenCycles">The cycles added when a conditional branch is taken.</param>
/// <remarks>Brought over from OpcodeTable.cs in V1 (6502-builder, c25b817).</remarks>
internal readonly record struct OpcodeData(
    string? Mnemonic, AddressingMode Mode, int Bytes, int Cycles, int PageCrossedCycles = 0, int BranchTakenCycles = 0);

/// <summary>How an instruction of the 6502 family finds its operand, with the datasheet's notation.</summary>
internal enum AddressingMode
{
    /// <summary><c>i</c>: no operand.</summary>
    Implied,

    /// <summary><c>A</c>: the accumulator.</summary>
    Accumulator,

    /// <summary><c>#</c>: the byte after the opcode.</summary>
    Immediate,

    /// <summary><c>zp</c>: a byte of page zero.</summary>
    ZeroPage,

    /// <summary><c>zp,x</c>: page zero, indexed with X.</summary>
    ZeroPageX,

    /// <summary><c>zp,y</c>: page zero, indexed with Y.</summary>
    ZeroPageY,

    /// <summary><c>(zp,x)</c>: through a pointer in page zero, indexed with X first.</summary>
    ZeroPageXIndirect,

    /// <summary><c>(zp),y</c>: through a pointer in page zero, then indexed with Y.</summary>
    ZeroPageIndirectY,

    /// <summary><c>(zp)</c>: through a pointer in page zero.</summary>
    ZeroPageIndirect,

    /// <summary><c>a</c>: a full address.</summary>
    Absolute,

    /// <summary><c>a,x</c>: a full address, indexed with X.</summary>
    AbsoluteX,

    /// <summary><c>a,y</c>: a full address, indexed with Y.</summary>
    AbsoluteY,

    /// <summary><c>(a)</c>: through a pointer at a full address.</summary>
    AbsoluteIndirect,

    /// <summary><c>(a,x)</c>: through a pointer at a full address indexed with X.</summary>
    AbsoluteXIndirect,

    /// <summary><c>r</c>: a branch, relative to the program counter.</summary>
    Relative,

    /// <summary><c>zp,r</c>: a byte of page zero, then a relative branch.</summary>
    ZeroPageRelative,

    /// <summary><c>s</c>: the stack.</summary>
    Stack,
}
