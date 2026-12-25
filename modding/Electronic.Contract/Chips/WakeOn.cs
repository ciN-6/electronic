namespace Electronic.Contract.Chips;

/// <summary>What wakes a chip on one of its pin groups. An undefined level never does (ADR-0018).</summary>
public enum WakeOn
{
    /// <summary>Nothing: the chip reads the group when something else wakes it, as a processor does its data bus.</summary>
    Never,

    /// <summary>A pin of the group takes another level.</summary>
    Change,

    /// <summary>The one pin of the group goes from 0 to 1.</summary>
    Rise,

    /// <summary>The one pin of the group goes from 1 to 0.</summary>
    Fall,

    /// <summary>The one pin of the group goes from one level to the other.</summary>
    Edge,
}
