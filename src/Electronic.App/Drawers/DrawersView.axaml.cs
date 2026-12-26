using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Electronic.App.Look;
using Electronic.App.Panels;
using Electronic.Contract;

namespace Electronic.App.Drawers;

/// <summary>
/// The workbench in the middle of the four drawers, and the gestures on them: a tab clicked or dragged, a drawer or a tab
/// group resized. What the player did is told to <see cref="Kept"/> once the gesture ends.
/// </summary>
/// <remarks>Brought over from CareerView.axaml.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed partial class DrawersView : UserControl
{
    /// <summary>How far the pointer goes before a press on a tab becomes a drag.</summary>
    private const double DragThreshold = 4;

    private PanelDesk? _desk;
    private DrawerView[] _drawers = [];

    // The gesture under way: a tab pressed or dragged, a drawer's grip, or the handle of a group.
    private string? _tab;
    private bool _dragging;
    private Point _pressedAt;
    private (DrawerView Drawer, double Size)? _grip;
    private (DrawerView Drawer, TabGroup Before, TabGroup After, double Share)? _split;

    public DrawersView()
    {
        InitializeComponent();
        PaletteBrushes.AddControls(Resources);
        AddHandler(PointerCaptureLostEvent, (_, e) =>
        {
            if (e.Source != this)
                return;

            // A size being dragged stays as it is shown, so it is kept.
            var resized = _grip is not null || _split is not null;
            End();
            if (resized)
                Kept?.Invoke();
        });
    }

    /// <summary>The player changed the arrangement.</summary>
    public event Action? Kept;

    /// <summary>What the drawers surround.</summary>
    public Control? Workbench
    {
        get => Center.Child;
        set => Center.Child = value;
    }

    public void Attach(PanelDesk desk)
    {
        _desk = desk;
        _drawers = [.. desk.Model.Drawers.Select(drawer => new DrawerView(this, desk, drawer))];
        foreach (var view in _drawers)
        {
            var side = view.Drawer.Side;
            Grid.SetColumn(view, side switch { DrawerSide.Left => 0, DrawerSide.Right => 2, _ => 1 });
            Grid.SetRow(view, side == DrawerSide.Bottom ? 2 : 0);
            Grid.SetRowSpan(view, view.Drawer.IsUpright ? 3 : 1);
            Layout.Children.Add(view);
        }

        desk.Model.Changed += Refresh;
        desk.Model.Resized += () =>
        {
            foreach (var view in _drawers)
                view.Resize();
        };
        Refresh();
    }

    /// <summary>A change the player asked: the panel closed from its tab or the View menu.</summary>
    public void Close(string id)
    {
        _desk!.Model.Close(id);
        Kept?.Invoke();
    }

    public void Open(string id)
    {
        _desk!.Model.Open(id);
        Kept?.Invoke();
    }

    public void PressTab(string id, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        e.Pointer.Capture(this);
        _tab = id;
        _pressedAt = e.GetPosition(this);
        e.Handled = true;
    }

    public void PressGrip(DrawerView drawer, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        e.Pointer.Capture(this);
        _grip = (drawer, drawer.Drawer.Size);
        _pressedAt = e.GetPosition(this);
        e.Handled = true;
    }

    public void PressHandle(GroupView view, PointerPressedEventArgs e)
    {
        var drawer = _drawers.Single(each => _desk!.Model.Visible(each.Drawer).Contains(view.Group));
        var groups = _desk!.Model.Visible(drawer.Drawer);
        var index = groups.ToList().IndexOf(view.Group);
        if (index < 1 || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        e.Pointer.Capture(this);
        _split = (drawer, groups[index - 1], view.Group, groups[index - 1].Share);
        _pressedAt = e.GetPosition(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_desk is null || e.Pointer.Captured != this)
            return;

        var position = e.GetPosition(this);
        var moved = position - _pressedAt;
        if (_grip is var (grown, size))
        {
            _desk.Model.Resize(grown.Drawer.Side, size + grown.Drawer.Side switch
            {
                DrawerSide.Left => moved.X,
                DrawerSide.Right => -moved.X,
                DrawerSide.Top => moved.Y,
                _ => -moved.Y,
            });
        }
        else if (_split is var (drawer, before, after, share))
        {
            var length = drawer.Length;
            if (length <= 0)
                return;
            var total = _desk.Model.Visible(drawer.Drawer).Sum(group => group.Share);
            var delta = (drawer.Drawer.IsUpright ? moved.Y : moved.X) / length * total;
            _desk.Model.SetSplit(before, after, share + delta, DesktopLayoutMinimum(length, total));
        }
        else if (_tab is { } id)
        {
            if (!_dragging && Math.Sqrt(moved.X * moved.X + moved.Y * moved.Y) < DragThreshold)
                return;
            if (!_dragging)
                Lift(id);

            Canvas.SetLeft(Ghost, position.X + 8);
            Canvas.SetTop(Ghost, position.Y + 8);
            foreach (var view in _drawers)
                view.ZoneAt(position, this);
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_desk is null || e.Pointer.Captured != this)
            return;

        var position = e.GetPosition(this);
        var (tab, dragging, resized) = (_tab, _dragging, _grip is not null || _split is not null);
        // Where it falls is read while the drop zones are still lit.
        var zone = dragging ? _drawers.Select(view => (View: view, End: view.ZoneAt(position, this)))
            .FirstOrDefault(each => each.End is not null) : default;
        var group = dragging ? (this.InputHitTest(position) as Visual)?.GetSelfAndVisualAncestors()
            .Select(visual => (visual as Control)?.Tag).OfType<TabGroup>().FirstOrDefault() : null;
        var drawer = dragging ? _drawers.FirstOrDefault(view => view.IsVisible
            && view.TranslatePoint(default, this) is { } corner && new Rect(corner, view.Bounds.Size).Contains(position)) : null;
        End();
        e.Pointer.Capture(null);
        e.Handled = true;

        if (resized)
        {
            Kept?.Invoke();
        }
        else if (tab is not null)
        {
            var model = _desk.Model;
            if (!dragging)
                model.Click(tab);
            else if (zone.End is { } end)
                model.Split(tab, zone.View.Drawer.Side, end);
            else if (group is not null)
                model.Move(tab, group);
            else if (drawer is not null)
                model.Move(tab, drawer.Drawer.Side);
            else
                return;
            Kept?.Invoke();
        }
    }

    private static double DesktopLayoutMinimum(double length, double total) =>
        Host.Saves.DesktopLayout.MinimumSize / length * total;

    // Empty drawers show their edge, for a tab to be dropped there.
    private void Lift(string id)
    {
        _dragging = true;
        GhostText.Text = _desk!.Title(id);
        Ghost.IsVisible = true;
        foreach (var view in _drawers)
            view.Show(dragging: true);
        UpdateLayout();
        foreach (var view in _drawers)
            view.Light(id);
    }

    private void End()
    {
        var dragged = _dragging;
        (_tab, _dragging, _grip, _split) = (null, false, null, null);
        Ghost.IsVisible = false;
        if (!dragged)
            return;

        foreach (var view in _drawers)
            view.Light(null);
        Refresh();
    }

    private void Refresh()
    {
        foreach (var view in _drawers)
            view.Show(_dragging);
        _desk!.Catch();
    }
}
