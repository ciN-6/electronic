using Electronic.Contract;
using Electronic.Host.Saves;

namespace Electronic.App.Drawers;

/// <summary>An end of a drawer's body along its edge, where a tab dropped makes a new tab group.</summary>
internal enum DrawerEnd
{
    Start,
    End,
}

/// <summary>A run of tabs that shows one at a time.</summary>
internal sealed class TabGroup(IEnumerable<string> panels, string? active, double share)
{
    /// <summary>In tab order, shown or not: a panel that is not there keeps its place.</summary>
    public List<string> Panels { get; } = [.. panels];

    /// <summary>The last one the player chose, shown or not.</summary>
    public string? Chosen { get; set; } = active;

    public double Share { get; set; } = share;
}

internal sealed class Drawer(DrawerSide side, bool isOpen, double size)
{
    public DrawerSide Side { get; } = side;

    public List<TabGroup> Groups { get; } = [];

    public bool IsOpen { get; set; } = isOpen;

    public double Size { get; set; } = size;

    public bool IsUpright => Side is DrawerSide.Left or DrawerSide.Right;
}

/// <summary>
/// The four drawers and where each panel sits in them (ADR-0011). A panel has a tab while the playthrough has it and the
/// player has not closed it; its place is kept whatever happens, an id nobody brings included.
/// </summary>
/// <remarks>Brought over from DrawersViewModel.cs and DrawerViewModel.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class DrawersModel
{
    private readonly List<string> _known = [];
    private readonly HashSet<string> _available = new(StringComparer.Ordinal);
    private readonly List<string> _closed = [];
    private readonly Drawer[] _drawers;

    /// <param name="panels">Every panel the mods bring, in load order, with its default drawer.</param>
    /// <param name="layout">As the save had it; null for the default arrangement.</param>
    public DrawersModel(IEnumerable<(string Id, DrawerSide Side)> panels, DesktopLayout? layout = null)
    {
        _drawers = [.. Enum.GetValues<DrawerSide>().Select(Default)];
        var placed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var drawer in _drawers)
        {
            if (layout?.Drawers.FirstOrDefault(each => each.Side == drawer.Side) is not { } saved)
                continue;

            drawer.IsOpen = saved.IsOpen;
            drawer.Size = Math.Clamp(saved.Size, DesktopLayout.MinimumSize, DesktopLayout.MaximumSize);
            drawer.Groups.Clear();
            drawer.Groups.AddRange(saved.Groups
                .Select(group => new TabGroup(group.Panels.Where(placed.Add), group.ActivePanel, group.Share))
                .Where(group => group.Panels.Count > 0).ToList());
            if (drawer.Groups.Count == 0)
                drawer.Groups.Add(new([], null, 1));
        }

        _closed.AddRange(layout?.ClosedPanels ?? []);
        foreach (var (id, side) in panels)
        {
            _known.Add(id);
            if (placed.Add(id))
                this[side].Groups[0].Panels.Add(id);
        }
    }

    /// <summary>A tab came, went or moved, or a drawer folded or opened.</summary>
    public event Action? Changed;

    /// <summary>A drawer or a tab group changed size only.</summary>
    public event Action? Resized;

    public IReadOnlyList<Drawer> Drawers => _drawers;

    public Drawer this[DrawerSide side] => _drawers[(int)side];

    /// <summary>The panels the playthrough has, closed ones included.</summary>
    public IReadOnlyList<string> Available => [.. _known.Where(_available.Contains)];

    public bool IsClosed(string id) => _closed.Contains(id);

    public bool HasTab(string id) => _available.Contains(id) && !_closed.Contains(id);

    public IReadOnlyList<string> Tabs(TabGroup group) => [.. group.Panels.Where(HasTab)];

    /// <summary>The tab a group shows: the one chosen if it is there, else its first.</summary>
    public string? Active(TabGroup group) =>
        group.Chosen is { } chosen && group.Panels.Contains(chosen) && HasTab(chosen)
            ? chosen
            : group.Panels.FirstOrDefault(HasTab);

    /// <summary>The groups with a tab, which alone take room.</summary>
    public IReadOnlyList<TabGroup> Visible(Drawer drawer) => [.. drawer.Groups.Where(group => Active(group) is not null)];

    /// <summary>Whether the panel is on screen.</summary>
    public bool IsShown(string id) => _drawers.Any(drawer => drawer.IsOpen && drawer.Groups.Any(group => Active(group) == id));

    public void SetAvailable(string id, bool available)
    {
        if (available ? _available.Add(id) : _available.Remove(id))
            Changed?.Invoke();
    }

    /// <summary>The player closes a panel: it stays closed until <see cref="Open"/>.</summary>
    public void Close(string id)
    {
        if (_closed.Contains(id))
            return;

        _closed.Add(id);
        Changed?.Invoke();
    }

    /// <summary>Brings a panel to the front at the player's request.</summary>
    public void Open(string id)
    {
        var (drawer, group) = Holding(id);
        _closed.Remove(id);
        group.Chosen = id;
        drawer.IsOpen = true;
        Changed?.Invoke();
    }

    /// <summary>A click on a tab: shows it, or folds the drawer when it is the one shown.</summary>
    public void Click(string id)
    {
        var (drawer, group) = Holding(id);
        if (drawer.IsOpen && Active(group) == id)
        {
            drawer.IsOpen = false;
        }
        else
        {
            group.Chosen = id;
            drawer.IsOpen = true;
        }

        Changed?.Invoke();
    }

    /// <summary>A tab dropped on the tabs of a group: it goes to their end and is shown.</summary>
    public void Move(string id, TabGroup to)
    {
        var target = _drawers.First(drawer => drawer.Groups.Contains(to));
        var (source, group) = Holding(id);
        if (group != to)
        {
            group.Panels.Remove(id);
            to.Panels.Add(id);
            RemoveIfEmpty(source, group);
        }

        to.Chosen = id;
        target.IsOpen = true;
        Changed?.Invoke();
    }

    /// <summary>A tab dropped on a drawer: it goes to its first group.</summary>
    public void Move(string id, DrawerSide to) => Move(id, this[to].Groups[0]);

    /// <summary>
    /// Whether a tab group made at this end would leave every visible group at least
    /// <see cref="DesktopLayout.MinimumSize"/> long.
    /// </summary>
    /// <param name="length">The length of the drawer along its edge.</param>
    public bool CanSplit(string id, DrawerSide side, DrawerEnd end, double length)
    {
        var groups = Visible(this[side]);
        var shares = groups.Select(group => group.Share).ToList();
        var index = groups.ToList().FindIndex(group => group.Panels.Contains(id));
        // Its only tab there already: splitting would change nothing.
        if (index >= 0 && Tabs(groups[index]).Count == 1 && groups.Count == 1)
            return false;

        Insert(shares, end);
        if (index >= 0 && Tabs(groups[index]).Count == 1)
            Take(shares, end == DrawerEnd.Start ? index + 1 : index);
        return shares.Min() / shares.Sum() * length >= DesktopLayout.MinimumSize;
    }

    /// <summary>A tab dropped on an end of a drawer's body: a new group there, with an equal share.</summary>
    public void Split(string id, DrawerSide side, DrawerEnd end)
    {
        var target = this[side];
        var (source, group) = Holding(id);
        var shares = target.Groups.Select(each => each.Share).ToList();
        Insert(shares, end);
        var made = new TabGroup([], id, 1);
        target.Groups.Insert(end == DrawerEnd.Start ? 0 : target.Groups.Count, made);
        for (var i = 0; i < shares.Count; i++)
            target.Groups[i].Share = shares[i];

        group.Panels.Remove(id);
        made.Panels.Add(id);
        RemoveIfEmpty(source, group);
        target.IsOpen = true;
        Changed?.Invoke();
    }

    public void Resize(DrawerSide side, double size)
    {
        this[side].Size = Math.Clamp(size, DesktopLayout.MinimumSize, DesktopLayout.MaximumSize);
        Resized?.Invoke();
    }

    /// <summary>
    /// The handle between two groups dragged: <paramref name="first"/> takes <paramref name="share"/> of what the two
    /// have together, each keeping at least <paramref name="minimum"/>.
    /// </summary>
    public void SetSplit(TabGroup first, TabGroup second, double share, double minimum)
    {
        var both = first.Share + second.Share;
        minimum = Math.Clamp(minimum, both / 1000, both / 2);
        first.Share = Math.Clamp(share, minimum, both - minimum);
        second.Share = both - first.Share;
        Resized?.Invoke();
    }

    public DesktopLayout ToLayout() => new(
    [
        .. _drawers.Select(drawer => new DrawerState(
            drawer.Side,
            [
                .. drawer.Groups.Select(group => new TabGroupState(
                    [.. group.Panels],
                    group.Chosen is { } chosen && group.Panels.Contains(chosen) ? chosen : null,
                    group.Share)),
            ],
            drawer.IsOpen,
            drawer.Size)),
    ])
    {
        ClosedPanels = [.. _closed],
    };

    // Narrower than in V1, so that the Inventory and an explanation leave the workbench half of a window 1280 wide; the
    // top drawer folded.
    private static Drawer Default(DrawerSide side)
    {
        var drawer = side switch
        {
            DrawerSide.Left => new Drawer(side, true, 260),
            DrawerSide.Right => new Drawer(side, true, 360),
            DrawerSide.Top => new Drawer(side, false, 220),
            _ => new Drawer(side, true, 180),
        };
        drawer.Groups.Add(new([], null, 1));
        return drawer;
    }

    private (Drawer, TabGroup) Holding(string id) =>
        _drawers.SelectMany(drawer => drawer.Groups.Select(group => (drawer, group)))
            .First(each => each.group.Panels.Contains(id));

    private static void RemoveIfEmpty(Drawer drawer, TabGroup group)
    {
        if (group.Panels.Count > 0 || drawer.Groups.Count < 2)
            return;

        var shares = drawer.Groups.Select(each => each.Share).ToList();
        Take(shares, drawer.Groups.IndexOf(group));
        drawer.Groups.Remove(group);
        for (var i = 0; i < shares.Count; i++)
            drawer.Groups[i].Share = shares[i];
    }

    /// <summary>A new group takes an equal share and the others shrink to leave it room.</summary>
    private static void Insert(List<double> shares, DrawerEnd end)
    {
        var (count, total) = (shares.Count, shares.Count == 0 ? 1 : shares.Sum());
        for (var i = 0; i < count; i++)
            shares[i] = shares[i] / total * count / (count + 1);
        shares.Insert(end == DrawerEnd.Start ? 0 : count, 1.0 / (count + 1));
    }

    /// <summary>The neighbours of the share taken out have half of it each, or all of it for the one at an end.</summary>
    private static void Take(List<double> shares, int index)
    {
        var freed = shares[index];
        shares.RemoveAt(index);
        if (index > 0 && index < shares.Count)
        {
            shares[index - 1] += freed / 2;
            shares[index] += freed / 2;
        }
        else if (shares.Count > 0)
        {
            shares[index > 0 ? index - 1 : 0] += freed;
        }
    }
}
