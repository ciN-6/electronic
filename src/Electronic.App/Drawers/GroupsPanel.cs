using Avalonia;
using Avalonia.Controls;

namespace Electronic.App.Drawers;

/// <summary>Lays the tab groups of a drawer along its edge, each taking its share of the length.</summary>
/// <remarks>Brought over from GroupsPanel.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class GroupsPanel(bool stacked) : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        var length = stacked ? availableSize.Height : availableSize.Width;
        var total = Total();
        double along = 0, across = 0;
        foreach (var child in Children)
        {
            var part = double.IsInfinity(length) ? double.PositiveInfinity : length * ShareOf(child) / total;
            child.Measure(stacked ? new Size(availableSize.Width, part) : new Size(part, availableSize.Height));
            along += stacked ? child.DesiredSize.Height : child.DesiredSize.Width;
            across = Math.Max(across, stacked ? child.DesiredSize.Width : child.DesiredSize.Height);
        }

        return stacked ? new Size(across, along) : new Size(along, across);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var length = stacked ? finalSize.Height : finalSize.Width;
        var total = Total();
        double offset = 0;
        foreach (var child in Children)
        {
            var part = length * ShareOf(child) / total;
            child.Arrange(stacked ? new Rect(0, offset, finalSize.Width, part) : new Rect(offset, 0, part, finalSize.Height));
            offset += part;
        }

        return finalSize;
    }

    private double Total()
    {
        var total = Children.Sum(ShareOf);
        return total > 0 ? total : 1;
    }

    private static double ShareOf(Control child) => child is GroupView { Group.Share: > 0 } view ? view.Group.Share : 1;
}
