namespace Electronic.Contract;

/// <summary>The kinds of control a part has.</summary>
public enum ControlKind
{
    /// <summary>One position out of several, numbered from 0.</summary>
    Selector,

    /// <summary>On or off, 1 or 0, and stays so.</summary>
    Switch,

    /// <summary>1 while held, then 0.</summary>
    PushButton,
}

/// <summary>
/// A control of a part. Its value is kept with the build, 0 when the part is placed. The chip and the contacts of the part
/// name it by its rank among the controls.
/// </summary>
/// <remarks>Brought over from ControlData.cs in V1 (6502-builder, c25b817).</remarks>
public sealed record ControlData
{
    /// <param name="id">Unique within the part.</param>
    /// <param name="bounds">Where the player operates it, in thousandths of an inch from the origin of the part.</param>
    /// <param name="positions">How many a selector has, at least 2; 2 for any other.</param>
    public ControlData(string id, ControlKind kind, PaintRectangle bounds, int positions = 2)
    {
        if (!Ids.IsValid(id))
            throw new ArgumentException($"'{id}' is not an id.", nameof(id));
        if (positions < 2 || (positions != 2 && kind != ControlKind.Selector))
            throw new ArgumentOutOfRangeException(nameof(positions), positions, "2, or more for a selector.");

        Id = id;
        Kind = kind;
        Bounds = bounds;
        Positions = positions;
    }

    public string Id { get; }

    public ControlKind Kind { get; }

    public PaintRectangle Bounds { get; }

    /// <summary>How many values it takes, from 0.</summary>
    public int Positions { get; }
}
