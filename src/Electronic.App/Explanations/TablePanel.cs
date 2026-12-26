using Avalonia;
using Avalonia.Controls;

namespace Electronic.App.Explanations;

/// <summary>
/// The cells of a table, row after row. A column is as wide as its longest line; when the table would not fit, the
/// narrow columns keep their width and the others share what is left, their text wrapping.
/// </summary>
internal sealed class TablePanel(int columns) : Panel
{
    private double[] _widths = new double[columns];
    private double[] _heights = [];

    protected override Size MeasureOverride(Size availableSize)
    {
        var longest = new double[columns];
        for (var i = 0; i < Children.Count; i++)
        {
            Children[i].Measure(Size.Infinity);
            longest[i % columns] = Math.Max(longest[i % columns], Children[i].DesiredSize.Width);
        }

        _widths = Fit(longest, availableSize.Width);
        _heights = new double[Children.Count / columns];
        for (var i = 0; i < Children.Count; i++)
        {
            Children[i].Measure(new Size(_widths[i % columns], double.PositiveInfinity));
            _heights[i / columns] = Math.Max(_heights[i / columns], Children[i].DesiredSize.Height);
        }

        return new(_widths.Sum(), _heights.Sum());
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var y = 0.0;
        for (var row = 0; row < _heights.Length; row++)
        {
            var x = 0.0;
            for (var column = 0; column < columns; column++)
            {
                Children[row * columns + column].Arrange(new(x, y, _widths[column], _heights[row]));
                x += _widths[column];
            }

            y += _heights[row];
        }

        return finalSize;
    }

    private static double[] Fit(double[] longest, double room)
    {
        var widths = (double[])longest.Clone();
        if (longest.Sum() <= room)
            return widths;

        var left = room;
        var sharing = longest.Length;
        foreach (var column in Enumerable.Range(0, longest.Length).OrderBy(column => longest[column]))
        {
            widths[column] = Math.Min(longest[column], left / sharing);
            left -= widths[column];
            sharing--;
        }

        return widths;
    }
}
