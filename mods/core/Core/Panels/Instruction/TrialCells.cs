using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Electronic.Contract.Panels;

namespace Core.Panels.Instruction;

/// <summary>
/// A trial, drawn as a row of cells, one per work unit, full up to its progress; as one continuous bar when the trial is
/// too long for its cells to fit in the width there is.
/// </summary>
/// <remarks>Brought over from TrialCells.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class TrialCells : Control
{
    private static readonly StyledProperty<IBrush?> FullProperty = AvaloniaProperty.Register<TrialCells, IBrush?>("Full");

    private static readonly StyledProperty<IBrush?> EmptyProperty = AvaloniaProperty.Register<TrialCells, IBrush?>("Empty");

    private const double RowHeight = 12, Gap = 2, NarrowestCell = 4, WidestCell = 16;

    private int _length;
    private int _progress;

    static TrialCells() => AffectsRender<TrialCells>(FullProperty, EmptyProperty);

    public TrialCells()
    {
        this[!FullProperty] = new DynamicResourceExtension(PaletteRoles.Accent);
        this[!EmptyProperty] = new DynamicResourceExtension(PaletteRoles.SubtleBorder);
    }

    /// <summary>Shows <paramref name="progress"/> work units of the <paramref name="length"/> of a complete trial.</summary>
    public void Show(int progress, int length)
    {
        if (progress == _progress && length == _length)
            return;

        (_progress, _length) = (progress, length);
        InvalidateMeasure();
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_length <= 0)
            return;

        var (full, empty) = (GetValue(FullProperty) ?? Brushes.Transparent, GetValue(EmptyProperty) ?? Brushes.Transparent);
        var cell = Math.Min(WidestCell, (Bounds.Width + Gap) / _length - Gap);
        if (cell < NarrowestCell)
        {
            var bar = new Rect(Bounds.Size);
            context.FillRectangle(empty, bar);
            context.FillRectangle(full, bar.WithWidth(bar.Width * Math.Clamp((double)_progress / _length, 0, 1)));
            return;
        }

        for (var index = 0; index < _length; index++)
            context.FillRectangle(index < _progress ? full : empty, new(index * (cell + Gap), 0, cell, Bounds.Height));
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(Math.Min(Math.Max(0, _length * (WidestCell + Gap) - Gap), availableSize.Width), RowHeight);
}
