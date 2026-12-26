using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Rendering;

namespace Electronic.App.Explanations;

/// <summary>
/// A block of an explanation's text, selectable and wrapping. Avalonia has no hyperlink inline, so a link is a run whose
/// place in the text is kept, and the pointer is looked up in the layout.
/// </summary>
/// <remarks>Brought over from ExplanationTextBlock.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class ExplanationTextBlock : SelectableTextBlock, ICustomHitTest
{
    private readonly Action<ReferenceTarget?> _hovered;
    private readonly Action<ReferenceTarget> _clicked;
    private ReferenceTarget? _under;
    private ReferenceTarget? _pressed;
    private Point _pressedAt;

    /// <param name="references">Where each link is in the text, from its first character to just past its last.</param>
    public ExplanationTextBlock(
        IReadOnlyList<(int Start, int End, ReferenceTarget Target)> references,
        Action<ReferenceTarget?> hovered, Action<ReferenceTarget> clicked)
    {
        References = references;
        (_hovered, _clicked) = (hovered, clicked);
        TextWrapping = TextWrapping.Wrap;
        Inlines = [];
        // The text takes the press for its selection.
        AddHandler(PointerPressedEvent, OnPressed, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, OnReleased, handledEventsToo: true);
    }

    public IReadOnlyList<(int Start, int End, ReferenceTarget Target)> References { get; }

    /// <summary>Whether the pointer goes through the text, except on its links, to what holds it.</summary>
    public bool LinksOnly { get; set; }

    public bool HitTest(Point point) => !LinksOnly || ReferenceAt(point) is not null;

    protected override Type StyleKeyOverride => typeof(SelectableTextBlock);

    /// <summary>The link at a point of the control, if any.</summary>
    public ReferenceTarget? ReferenceAt(Point point)
    {
        if (References.Count == 0)
            return null;

        var hit = TextLayout.HitTestPoint(point - new Point(Padding.Left, Padding.Top));
        if (!hit.IsInside)
            return null;

        foreach (var (start, end, target) in References)
        {
            if (hit.TextPosition >= start && hit.TextPosition < end)
                return target;
        }

        return null;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Hover(ReferenceAt(e.GetPosition(this)));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Hover(null);
    }

    private void Hover(ReferenceTarget? target)
    {
        if (target == _under)
            return;

        _under = target;
        Cursor = target is null ? null : new(StandardCursorType.Hand);
        _hovered(target);
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        _pressedAt = e.GetPosition(this);
        _pressed = e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ? ReferenceAt(_pressedAt) : null;
    }

    // A drag over a link selects its words and goes nowhere.
    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        var (pressed, at) = (_pressed, e.GetPosition(this));
        _pressed = null;
        if (pressed is not null && ReferenceAt(at) == pressed && Point.Distance(at, _pressedAt) < 4)
            _clicked(pressed);
    }
}
