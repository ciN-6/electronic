using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Electronic.App.Panels;

namespace Electronic.App.Drawers;

/// <summary>
/// One tab group of a drawer: the panel it shows, under the line that separates it from the group before, which is
/// dragged to share the room between the two.
/// </summary>
/// <remarks>Brought over from GroupHandle.cs and DrawerView.axaml in V1 (6502-builder, c25b817).</remarks>
internal sealed class GroupView : Panel
{
    private const double HandleThickness = 5;

    private readonly Decorator _content = new();
    private readonly Border _line = new() { Classes = { "group-line" } };

    public GroupView(TabGroup group, bool stacked, Action<GroupView, PointerPressedEventArgs> pressed)
    {
        Group = group;
        Handle = new Border { Classes = { "handle" } };
        if (stacked)
        {
            _line.Height = 2;
            _line.VerticalAlignment = VerticalAlignment.Top;
            Handle.Height = HandleThickness;
            Handle.VerticalAlignment = VerticalAlignment.Top;
            Handle.Cursor = new(StandardCursorType.SizeNorthSouth);
        }
        else
        {
            _line.Width = 2;
            _line.HorizontalAlignment = HorizontalAlignment.Left;
            Handle.Width = HandleThickness;
            Handle.HorizontalAlignment = HorizontalAlignment.Left;
            Handle.Cursor = new(StandardCursorType.SizeWestEast);
        }

        Handle.PointerPressed += (_, e) => pressed(this, e);
        Children.Add(_content);
        Children.Add(_line);
        Children.Add(Handle);
        _content.Margin = stacked ? new Thickness(0, 2, 0, 0) : new Thickness(2, 0, 0, 0);
    }

    public TabGroup Group { get; }

    public Border Handle { get; }

    /// <summary>The first group of a drawer has nothing before it.</summary>
    public bool IsFirst
    {
        set => _line.IsVisible = Handle.IsVisible = !value;
    }

    /// <summary>The panel shown; a panel moves from group to group with its view.</summary>
    public void Show(PanelHost host)
    {
        if (_content.Child == host)
            return;

        (host.Parent as Decorator)?.SetCurrentValue(Decorator.ChildProperty, null);
        _content.Child = host;
    }
}
