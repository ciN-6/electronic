using Avalonia.Controls;
using Electronic.Contract;
using Electronic.Contract.Panels;

namespace Core.Panels.Shared;

/// <summary>
/// The lines of parts of a panel under a header that stays in sight: what the panel says at its top, its search field,
/// then the lines the search lets through, which alone scroll. A line is kept as long as its copy is listed, so that what
/// the player set on it stays.
/// </summary>
internal sealed class PartList<TLine> : DockPanel
    where TLine : Control
{
    private readonly Dictionary<PartCopy, (TLine Line, string Name)> _lines = [];
    private readonly StackPanel _shown = new() { Name = "lines" };
    private readonly TextBlock _nothing = PanelLook.Aside();
    private readonly SearchBox _search;
    private readonly IPanelContext _context;
    private readonly string _emptyKey;
    private readonly string _noMatchKey;
    private IReadOnlyList<PartCopy> _order = [];

    /// <param name="top">Above the search field; null for none.</param>
    /// <param name="emptyKey">Said while there is nothing to list.</param>
    /// <param name="noMatchKey">Said when the search lets nothing through; it takes <c>{text}</c>.</param>
    public PartList(IPanelContext context, Control? top, string emptyKey, string noMatchKey)
    {
        _context = context;
        _emptyKey = emptyKey;
        _noMatchKey = noMatchKey;
        _search = new(context);
        _search.Typed += Filter;
        _nothing.Name = "nothing";

        var header = new StackPanel { Spacing = 8, Margin = new(12, 8, 12, 4) };
        if (top is not null)
            header.Children.Add(top);
        header.Children.Add(_search);
        header.Children.Add(_nothing);
        SetDock(header, Avalonia.Controls.Dock.Top);
        Children.Add(header);
        _shown.Margin = new(4, 0, 4, 4);
        Children.Add(new ScrollViewer
        {
            Name = "list",
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = _shown,
        });
        Styles.AddRange(PanelLook.RowStyles());
    }

    /// <summary>The line of each copy listed, shown or hidden by the search.</summary>
    public IEnumerable<(PartCopy Copy, TLine Line)> Lines => _lines.Select(line => (line.Key, line.Value.Line));

    /// <param name="copies">What to list, in order.</param>
    /// <param name="make">A new line, with the name the search looks at.</param>
    public void Show(IReadOnlyList<PartCopy> copies, Func<PartCopy, (TLine Line, string Name)> make)
    {
        _order = copies;
        foreach (var gone in _lines.Keys.Except(copies).ToList())
            _lines.Remove(gone);
        foreach (var copy in copies)
        {
            if (!_lines.ContainsKey(copy))
                _lines.Add(copy, make(copy));
        }

        Filter();
    }

    private void Filter()
    {
        var typed = _search.Text ?? "";
        var matching = _order.Where(copy => ListSearch.Matches(typed, _lines[copy].Name)).Select(copy => (Control)_lines[copy].Line).ToList();

        // Only what comes or goes is touched: a field of a line that stays keeps the focus.
        for (var index = _shown.Children.Count - 1; index >= 0; index--)
        {
            if (!matching.Contains(_shown.Children[index]))
                _shown.Children.RemoveAt(index);
        }

        for (var index = 0; index < matching.Count; index++)
        {
            if (index >= _shown.Children.Count || _shown.Children[index] != matching[index])
                _shown.Children.Insert(index, matching[index]);
        }

        _search.IsVisible = _order.Count > 0;
        _nothing.IsVisible = matching.Count == 0;
        _nothing.Text = _order.Count == 0
            ? _context.Text(new(_emptyKey))
            : _context.Text(new(_noMatchKey, MessageArgument.Raw("text", typed.Trim())));
    }
}
