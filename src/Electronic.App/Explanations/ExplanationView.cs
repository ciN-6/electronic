using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Electronic.Contract;
using Electronic.Contract.Panels;
using TextAlignment = Avalonia.Media.TextAlignment;

namespace Electronic.App.Explanations;

/// <summary>
/// An explanation document turned into controls, as narrow as a drawer can be: text wraps, a table shares the width out
/// and a long line of code scrolls by itself. Each level-2 heading folds what follows it into a Section.
/// </summary>
/// <remarks>Brought over from ExplanationView.cs in V1 (6502-builder, c25b817), its Sections in d64d345.</remarks>
internal sealed class ExplanationView : UserControl
{
    private static readonly FontFamily Monospace = new("Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, monospace");

    private readonly Func<Message, string> _text;
    private readonly Action<ReferenceTarget?> _hovered;
    private readonly Action<ReferenceTarget> _clicked;

    /// <param name="text">Says why something cannot be shown.</param>
    /// <param name="hovered">Told of the link under the pointer each time it changes, or of none.</param>
    /// <param name="clicked">Told of a link clicked.</param>
    /// <param name="sections">The Sections to show open and whom to tell; with none, the first is open.</param>
    public ExplanationView(
        ExplanationDocument document, Func<Message, string> text,
        Action<ReferenceTarget?> hovered, Action<ReferenceTarget> clicked, ExplanationSections? sections = null)
    {
        (_text, _hovered, _clicked) = (text, hovered, clicked);
        var blocks = Sections(document.Blocks, sections);
        blocks.Margin = new(12, 10);
        Content = blocks;
    }

    // A panel closed under the pointer is not told that the pointer left.
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _hovered(null);
    }

    private StackPanel Stack(IReadOnlyList<ExplanationBlock> blocks, double spacing)
    {
        var stack = new StackPanel { Spacing = spacing };
        stack.Children.AddRange(blocks.Select(Block));
        return stack;
    }

    // What precedes the first level-2 heading is always shown; each of those headings toggles what follows it.
    private StackPanel Sections(IReadOnlyList<ExplanationBlock> blocks, ExplanationSections? sections)
    {
        var stack = new StackPanel { Spacing = 10 };
        var toggles = new List<ToggleButton>();
        StackPanel? body = null;
        foreach (var block in blocks)
        {
            if (block is not Heading { Level: 2 } heading)
            {
                (body ?? stack).Children.Add(Block(block));
                continue;
            }

            var rank = toggles.Count;
            var open = sections?.Open?.Contains(rank) ?? rank == 0;
            body = new() { Spacing = 10, IsVisible = open, Classes = { "section-body" } };
            var toggle = SectionHeader(heading, open, body);
            toggle.IsCheckedChanged += (_, _) => sections?.Toggled(
                [.. Enumerable.Range(0, toggles.Count).Where(each => toggles[each].IsChecked == true)]);
            toggles.Add(toggle);
            stack.Children.Add(toggle);
            stack.Children.Add(body);
        }

        return stack;
    }

    // A button, so that a click, Enter and Space toggle the Section, and one that says whether it is open.
    private ToggleButton SectionHeader(Heading heading, bool open, StackPanel body)
    {
        var mark = new TextBlock { Text = Mark(open), FontSize = 15, Width = 14, Classes = { "mark" } };
        var title = Title(heading, "heading2", 15, 0);
        // Its links alone answer the pointer: a press anywhere else is the button's.
        title.LinksOnly = true;
        title.Focusable = false;
        Avalonia.Controls.Grid.SetColumn(title, 1);
        var toggle = new ToggleButton
        {
            IsChecked = open,
            Content = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 4, Children = { mark, title } },
            Margin = new(0, 8, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Classes = { "section-toggle" },
        };
        AutomationProperties.SetName(toggle, title.Inlines!.Text);
        // Ahead of whoever is told of it: the view shows it at once.
        toggle.IsCheckedChanged += (_, _) =>
        {
            body.IsVisible = toggle.IsChecked == true;
            mark.Text = Mark(body.IsVisible);
        };
        // A click gives the keys back to the workbench, so that Space pans it. Reached by Tab, the heading keeps them.
        toggle.AddHandler(
            PointerReleasedEvent, (_, _) => TopLevel.GetTopLevel(toggle)?.FocusManager?.Focus(null),
            handledEventsToo: true);
        return toggle;
    }

    private static string Mark(bool open) => open ? "▾" : "▸";

    private Control Block(ExplanationBlock block) => block switch
    {
        Heading { Level: 1 } heading => Title(heading, "heading1", 18, 0),
        Heading heading => Title(heading, "heading2", 15, 8),
        Paragraph paragraph => Text(paragraph.Inlines, "paragraph"),
        CodeListing code => Code(code),
        ExplanationList list => List(list),
        Table table => Grid(table),
        Unreadable unreadable => new TextBlock
        {
            Text = _text(unreadable.Why),
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush(PaletteRoles.TroubleText),
            Classes = { "unreadable" },
        },
        _ => throw new ArgumentException($"An explanation has no block {block.GetType().Name}.", nameof(block)),
    };

    private ExplanationTextBlock Title(Heading heading, string kind, double size, double above)
    {
        var title = Text(heading.Inlines, kind);
        title.FontSize = size;
        title.FontWeight = FontWeight.Bold;
        title.Margin = new(0, above, 0, 0);
        return title;
    }

    private ExplanationTextBlock Text(IReadOnlyList<ExplanationInline> inlines, string kind)
    {
        var references = new List<(int Start, int End, ReferenceTarget Target)>();
        var block = new ExplanationTextBlock(references, _hovered, _clicked) { Classes = { kind } };
        var length = 0;
        block.Inlines!.AddRange(inlines.Select(Build));
        return block;

        Inline Build(ExplanationInline inline)
        {
            switch (inline)
            {
                case PlainText plain:
                    return Run(plain.Text);
                case InlineCode code:
                    var run = Run(code.Code);
                    run.FontFamily = Monospace;
                    return run;
                case LineBreak:
                    return Run("\n");
                case UnreadableInline unreadable:
                    var why = Run(_text(unreadable.Why));
                    why.Foreground = Brush(PaletteRoles.TroubleText);
                    return why;
                case Emphasis emphasis:
                    Span span = emphasis.Strong ? new Bold() : new Italic();
                    span.Inlines.AddRange(emphasis.Inlines.Select(Build));
                    return span;
                case Reference reference:
                    var start = length;
                    var link = new Span { Foreground = Brush(PaletteRoles.Accent), TextDecorations = TextDecorations.Underline };
                    link.Inlines.AddRange(reference.Inlines.Select(Build).ToList());
                    references.Add((start, length, reference.Target));
                    return link;
                default:
                    throw new ArgumentException($"An explanation has no inline {inline.GetType().Name}.", nameof(inline));
            }
        }

        Run Run(string text)
        {
            length += text.Length;
            return new(text);
        }
    }

    // Long lines scroll, so that what is lined up stays so.
    private Border Code(CodeListing code) => new()
    {
        BorderThickness = new(2),
        BorderBrush = Brush(PaletteRoles.SubtleBorder),
        Classes = { "code" },
        Child = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new SelectableTextBlock { Text = code.Code, FontFamily = Monospace, Margin = new(8, 6, 8, 12) },
        },
    };

    // A column of markers, a bullet or a number, beside a column of items, each its own blocks.
    private Grid List(ExplanationList list)
    {
        var grid = new Grid { ColumnDefinitions = new("Auto,*"), RowSpacing = 4 };
        for (var index = 0; index < list.Items.Count; index++)
        {
            grid.RowDefinitions.Add(new(GridLength.Auto));
            var marker = new TextBlock
            {
                Text = list.Numbered ? $"{list.Start + index}." : "•",
                Margin = new(2, 0, 8, 0),
                Classes = { "marker" },
            };
            var item = Stack(list.Items[index], spacing: 6);
            Avalonia.Controls.Grid.SetRow(marker, index);
            Avalonia.Controls.Grid.SetRow(item, index);
            Avalonia.Controls.Grid.SetColumn(item, 1);
            grid.Children.Add(marker);
            grid.Children.Add(item);
        }

        return grid;
    }

    private TablePanel Grid(Table table)
    {
        var columns = table.Rows.Select(row => row.Cells.Count).Append(table.Alignments.Count).Max();
        var panel = new TablePanel(columns);
        foreach (var row in table.Rows)
        {
            for (var column = 0; column < columns; column++)
            {
                var text = Text(column < row.Cells.Count ? row.Cells[column] : [], row.IsHeader ? "header-cell" : "cell");
                text.TextAlignment = column >= table.Alignments.Count ? TextAlignment.Left : table.Alignments[column] switch
                {
                    ColumnAlignment.Centre => TextAlignment.Center,
                    ColumnAlignment.Right => TextAlignment.Right,
                    _ => TextAlignment.Left,
                };
                if (row.IsHeader)
                    text.FontWeight = FontWeight.SemiBold;
                panel.Children.Add(new Border
                {
                    Padding = new(4, 3, 6, 3),
                    BorderBrush = Brush(PaletteRoles.SubtleBorder),
                    BorderThickness = new(0, 0, 0, 1),
                    Child = text,
                });
            }
        }

        return panel;
    }

    private static IBrush? Brush(string role) =>
        Application.Current!.Resources.TryGetResource(role, null, out var brush) ? brush as IBrush : null;
}
