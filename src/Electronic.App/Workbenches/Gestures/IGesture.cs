using Electronic.Contract;

namespace Electronic.App.Workbenches.Gestures;

internal enum PointerKey
{
    Left,
    Middle,
    Right,
}

/// <summary>A line of the Parts list: a part at a grade.</summary>
internal readonly record struct PartAtGrade(PartData Part, string Grade);

/// <summary>The pointer at one moment, as a gesture sees it.</summary>
/// <param name="Key">The button pressed or released; for a move, the button held, right winning.</param>
/// <param name="X">Where it is in the viewport, in pixels.</param>
/// <param name="At">The point of the workbench under it.</param>
/// <param name="IsOverWorkbench">Whether it is over the viewport.</param>
/// <param name="Line">The line of the Parts list it is on, if any.</param>
internal readonly record struct PointerInput(
    PointerKey Key, double X, double Y, PaintPoint At, bool IsOverWorkbench, bool Shift = false, bool Space = false,
    PartAtGrade? Line = null);

/// <summary>One thing the player does with the pointer, from its press to its release.</summary>
internal interface IGesture
{
    /// <returns>Whether the gesture takes the press: it then gets what follows, until the release or a cancel.</returns>
    bool Press(PointerInput pointer);

    void Move(PointerInput pointer)
    {
    }

    void Release(PointerInput pointer)
    {
    }

    /// <summary>Gives the gesture up: nothing is sent.</summary>
    void Cancel()
    {
    }

    /// <summary>What it shows where it would land, if anything.</summary>
    PlacementPreview? Preview => null;

    /// <summary>The wire it is drawing, if it is.</summary>
    (PaintPoint From, PaintPoint To)? WireInProgress => null;
}
