using Electronic.Contract;

namespace Electronic.Host.Saves;

/// <summary>
/// Where the panels of a playthrough's drawers sit: for each drawer, its tab groups, folded or open, and its size. It is
/// part of the playthrough (ADR-0011); panels are named by their ids, which the view knows and the host only keeps, those
/// nobody brings included.
/// </summary>
/// <remarks>Brought over from DrawerLayout.cs in V1 (6502-builder, c25b817).</remarks>
public sealed record DesktopLayout(IReadOnlyList<DrawerState> Drawers)
{
    /// <summary>The narrowest a drawer's open body gets, in device-independent pixels.</summary>
    public const double MinimumSize = 120;

    /// <summary>The widest a drawer's open body gets, in device-independent pixels.</summary>
    public const double MaximumSize = 1200;

    /// <summary>
    /// The panels the player closed from their tab: they stay closed until the player reopens them or an action needs
    /// them. Their drawer keeps their place.
    /// </summary>
    public IReadOnlyList<string> ClosedPanels { get; init; } = [];

    /// <summary>With every size in range, one that is no number at the narrowest.</summary>
    internal DesktopLayout Clamped() => this with
    {
        Drawers = [.. Drawers.Select(drawer => drawer with
        {
            Size = double.IsNaN(drawer.Size) ? MinimumSize : Math.Clamp(drawer.Size, MinimumSize, MaximumSize),
        })],
    };

    /// <summary>
    /// Whether a file can hold it: each side once, each drawer with a tab group, each panel in one place, the active tab
    /// among those of its group, every share and size in range.
    /// </summary>
    internal bool IsValid()
    {
        var panels = new HashSet<string>(StringComparer.Ordinal);
        var sides = new HashSet<DrawerSide>();
        return Drawers.All(drawer =>
                Enum.IsDefined(drawer.Side) && sides.Add(drawer.Side) && drawer.Groups.Count > 0
                && drawer.Size is >= MinimumSize and <= MaximumSize
                && drawer.Groups.All(group =>
                    double.IsFinite(group.Share) && group.Share > 0
                    && group.Panels.All(panel => !string.IsNullOrEmpty(panel) && panels.Add(panel))
                    && (group.ActivePanel is null || group.Panels.Contains(group.ActivePanel))))
            && ClosedPanels.All(panel => !string.IsNullOrEmpty(panel))
            && ClosedPanels.Distinct(StringComparer.Ordinal).Count() == ClosedPanels.Count;
    }
}

/// <summary>One drawer of a <see cref="DesktopLayout"/>.</summary>
/// <param name="Groups">Its tab groups, in order along its edge: at least one.</param>
/// <param name="IsOpen">Open, or folded down to its tabs.</param>
/// <param name="Size">Its open body's width (left, right) or height (top, bottom).</param>
public sealed record DrawerState(DrawerSide Side, IReadOnlyList<TabGroupState> Groups, bool IsOpen, double Size);

/// <summary>Panels as tabs, one shown at a time.</summary>
/// <param name="Panels">In tab order, shown or not yet.</param>
/// <param name="ActivePanel">The id of the tab it shows, if any.</param>
/// <param name="Share">Its part of the drawer's length, against the other groups of the drawer: never pixels.</param>
public sealed record TabGroupState(IReadOnlyList<string> Panels, string? ActivePanel, double Share);
