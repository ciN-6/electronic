namespace Core.Tests.W65C02S;

/// <summary>One bus cycle as seen on the pins while PHI2 is high.</summary>
/// <param name="Address">The address bus.</param>
/// <param name="Data">The byte on the data bus.</param>
/// <param name="Write">Whether RWB was low.</param>
/// <param name="Sync">Whether SYNC was high: an opcode fetch.</param>
/// <param name="Vector">Whether VPB was low: a vector fetch.</param>
internal readonly record struct BusCycle(int Address, int Data, bool Write, bool Sync = false, bool Vector = false)
{
    public override string ToString() =>
        $"${Address:X4} {(Write ? "W" : "R")} ${Data:X2}{(Sync ? " sync" : "")}{(Vector ? " vector" : "")}";
}
