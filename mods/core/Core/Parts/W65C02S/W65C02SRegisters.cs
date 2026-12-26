namespace Core.Parts.W65C02S;

/// <summary>The registers of a W65C02S.</summary>
/// <param name="PC">The program counter.</param>
/// <param name="S">The stack pointer, in page 1.</param>
/// <param name="A">The accumulator.</param>
/// <param name="X">The X index register.</param>
/// <param name="Y">The Y index register.</param>
/// <param name="P">
/// The status register, NV1BDIZC: bit 5 always reads 1; B (bit 4) is kept as loaded, and PLP and RTI
/// clear it.
/// </param>
/// <remarks>Brought over from W65C02SRegisters.cs in V1 (6502-builder, c25b817).</remarks>
public readonly record struct W65C02SRegisters(ushort PC, byte S, byte A, byte X, byte Y, byte P);
