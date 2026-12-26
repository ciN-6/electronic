using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Electronic.App.Panels;
using Electronic.Contract;
using Path = Avalonia.Controls.Shapes.Path;

namespace Electronic.App.Drawers;

/// <summary>
/// One drawer. Its tabs sit on the screen's edge, turned upright on the left and right; its body opens beside them, and
/// its inner edge resizes it. A drawer with no tab takes no room, but for the time a tab is dragged.
/// </summary>
/// <remarks>Brought over from DrawerView.axaml.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class DrawerView : Border
{
    private const double GripThickness = 5;

    /// <summary>How far a drop zone reaches into the body from its end.</summary>
    private const double DropZoneDepth = 48;

    private readonly DrawersView _owner;
    private readonly PanelDesk _desk;
    private readonly Drawer _drawer;
    private readonly StackPanel _strip = new() { Orientation = Orientation.Horizontal };
    private readonly Border _grip;
    private readonly Panel _body = new() { ClipToBounds = true };
    private readonly GroupsPanel _groups;
    private readonly Dictionary<TabGroup, GroupView> _views = [];
    private readonly Border[] _zones;

    public DrawerView(DrawersView owner, PanelDesk desk, Drawer drawer)
    {
        _owner = owner;
        _desk = desk;
        _drawer = drawer;
        Name = $"drawer-{drawer.Side.ToString().ToLowerInvariant()}";
        Classes.Add("drawer");

        var upright = drawer.IsUpright;
        var (outer, inner) = drawer.Side switch
        {
            DrawerSide.Left => (Dock.Left, Dock.Right),
            DrawerSide.Right => (Dock.Right, Dock.Left),
            DrawerSide.Top => (Dock.Top, Dock.Bottom),
            _ => (Dock.Bottom, Dock.Top),
        };
        BorderThickness = inner switch
        {
            Dock.Right => new Thickness(0, 0, 2, 0),
            Dock.Left => new Thickness(2, 0, 0, 0),
            Dock.Bottom => new Thickness(0, 0, 0, 2),
            _ => new Thickness(0, 2, 0, 0),
        };

        var strip = new LayoutTransformControl
        {
            Child = _strip,
            MinWidth = 30,
            MinHeight = 30,
            LayoutTransform = upright ? new RotateTransform(90) : null,
        };
        _grip = new Border
        {
            Name = $"grip-{drawer.Side.ToString().ToLowerInvariant()}",
            Classes = { "handle" },
            Cursor = new Cursor(upright ? StandardCursorType.SizeWestEast : StandardCursorType.SizeNorthSouth),
        };
        if (upright)
            _grip.Width = GripThickness;
        else
            _grip.Height = GripThickness;
        _grip.PointerPressed += (_, e) => owner.PressGrip(this, e);

        _groups = new GroupsPanel(upright);
        _body.Children.Add(_groups);
        _zones = [.. Enum.GetValues<DrawerEnd>().Select(Zone)];

        DockPanel.SetDock(strip, outer);
        DockPanel.SetDock(_grip, inner);
        Child = new DockPanel { Children = { strip, _grip, _body } };
    }

    public Drawer Drawer => _drawer;

    // Styled as the border it is.
    protected override Type StyleKeyOverride => typeof(Border);

    /// <summary>The length of its body along its edge.</summary>
    public double Length => _drawer.IsUpright ? Bounds.Height : Bounds.Width;

    /// <summary>Its tabs and its groups, anew from the model.</summary>
    public void Show(bool dragging)
    {
        var model = _desk.Model;
        var visible = model.Visible(_drawer);
        IsVisible = visible.Count > 0 || dragging;
        _body.IsVisible = _grip.IsVisible = _drawer.IsOpen && visible.Count > 0;
        Classes.Set("expanded", _body.IsVisible);

        _strip.Children.Clear();
        foreach (var group in visible)
        {
            var tabs = new StackPanel { Orientation = Orientation.Horizontal, Tag = group, Classes = { "tabs" } };
            foreach (var id in model.Tabs(group))
                tabs.Children.Add(Tab(id, model.Active(group) == id));
            if (_strip.Children.Count > 0)
                _strip.Children.Add(new Border { Classes = { "group-line" }, Width = 2 });
            _strip.Children.Add(tabs);
        }

        var views = visible.Select(View).ToList();
        if (!_groups.Children.SequenceEqual(views))
        {
            _groups.Children.Clear();
            _groups.Children.AddRange(views);
        }

        foreach (var view in views)
        {
            view.IsFirst = view == views[0];
            view.Show(_desk.Host(model.Active(view.Group)!));
        }

        Resize();
    }

    public void Resize()
    {
        if (_drawer.IsUpright)
            _body.Width = _drawer.Size;
        else
            _body.Height = _drawer.Size;
        _groups.InvalidateMeasure();
    }

    /// <summary>Lights the drop zones where a tab dropped would make a group; none without a tab.</summary>
    public void Light(string? dragged)
    {
        foreach (var end in Enum.GetValues<DrawerEnd>())
        {
            var zone = _zones[(int)end];
            zone.IsVisible = dragged is not null && _body.IsVisible
                && _desk.Model.CanSplit(dragged, _drawer.Side, end, Length);
            zone.Classes.Set("hot", false);
        }
    }

    /// <summary>The lit drop zone under a point of <paramref name="relativeTo"/>, which it heats.</summary>
    public DrawerEnd? ZoneAt(Point position, Visual relativeTo)
    {
        DrawerEnd? found = null;
        foreach (var end in Enum.GetValues<DrawerEnd>())
        {
            var zone = _zones[(int)end];
            var hot = zone.IsVisible && zone.TranslatePoint(default, relativeTo) is { } corner
                && new Rect(corner, zone.Bounds.Size).Contains(position);
            zone.Classes.Set("hot", hot);
            if (hot)
                found = end;
        }

        return found;
    }

    private GroupView View(TabGroup group)
    {
        if (!_views.TryGetValue(group, out var view))
            _views[group] = view = new(group, _drawer.IsUpright, _owner.PressHandle);
        return view;
    }

    private Border Tab(string id, bool active)
    {
        var close = new Button
        {
            Name = $"close-{id}",
            Classes = { "tab-close" },
            Focusable = false,
            Content = new Path { Data = Geometry.Parse("M0,0 L8,8 M8,0 L0,8"), StrokeThickness = 1.5 },
        };
        ToolTip.SetTip(close, _desk.Text(new("app.panel-close")));
        close.Click += (_, _) => _owner.Close(id);

        var tab = new Border
        {
            Name = $"tab-{id}",
            Tag = id,
            Classes = { "tab" },
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { new TextBlock { Text = _desk.Title(id), VerticalAlignment = VerticalAlignment.Center }, close },
            },
        };
        tab.Classes.Set("active", active);
        tab.PointerPressed += (_, e) => _owner.PressTab(id, e);
        return tab;
    }

    private Border Zone(DrawerEnd end)
    {
        var zone = new Border
        {
            Name = $"zone-{_drawer.Side.ToString().ToLowerInvariant()}-{end.ToString().ToLowerInvariant()}",
            Classes = { "drop-zone" },
            IsHitTestVisible = false,
            IsVisible = false,
        };
        if (_drawer.IsUpright)
        {
            zone.Height = DropZoneDepth;
            zone.VerticalAlignment = end == DrawerEnd.Start ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        }
        else
        {
            zone.Width = DropZoneDepth;
            zone.HorizontalAlignment = end == DrawerEnd.Start ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        }

        _body.Children.Add(zone);
        return zone;
    }
}
