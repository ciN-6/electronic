using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Core.Contract;
using Core.Panels.Shared;
using Electronic.Contract;
using Electronic.Contract.Panels;

namespace Core.Panels.Inventory;

/// <summary>
/// The copies owned and not placed, one line per part and grade with how many are left. A press on a line takes one in
/// hand, by a click or by a drag to the workbench, and the line of the part in hand is marked.
/// </summary>
/// <remarks>Brought over from InventoryViewModel.cs and InventoryView.axaml in V1 (6502-builder, c25b817).</remarks>
public sealed class InventoryPanel : IPanel
{
    public string TitleKey => "core.panel.inventory";

    public DrawerSide DefaultDrawer => DrawerSide.Left;

    public bool ScrollsItself => true;

    public bool IsAvailable(IPlaythroughState state) => state.Find<CareerState>() is not null;

    public Control CreateView(IPanelContext context)
    {
        var names = new PartNames(context);
        var list = new PartList<Border>(context, null, "core.inventory.empty", "core.inventory.no-match") { Focusable = true };

        void Mark()
        {
            foreach (var (copy, line) in list.Lines)
                line.Classes.Set(PanelLook.InHand, context.InHand == copy);
        }

        void Show()
        {
            if (context.State.Find<CareerState>() is not { } career)
                return;

            var left = career.Inventory.ToDictionary(stock => stock.Copy, stock => stock.Count);
            list.Show(
                [.. left.Keys.OrderBy(copy => copy.PartId, StringComparer.Ordinal).ThenBy(names.Rank)],
                copy => (Line(context, copy, names.Of(copy)), names.Of(copy)));
            foreach (var (copy, line) in list.Lines)
                ((TextBlock)((Grid)line.Child!).Children[1]).Text =
                    context.Text(new("core.inventory.count", MessageArgument.Number("count", left[copy])));
            Mark();
            Point();
        }

        void Point()
        {
            foreach (var (copy, line) in list.Lines)
                line.Classes.Set(PanelLook.Pointed, context.PointedPart == copy.PartId);
        }

        context.StateChanged += Show;
        context.PointedPartChanged += Point;
        context.HandChanged += () =>
        {
            Mark();
            // A part taken in hand takes the keys away from the search field: Escape and Delete are the workbench's.
            if (context.InHand is not null && TopLevel.GetTopLevel(list)?.FocusManager is { } focus
                && focus.GetFocusedElement() is TextBox field && list.IsVisualAncestorOf(field))
                list.Focus();
        };
        Show();
        return list;
    }

    private static Border Line(IPanelContext context, PartCopy copy, string name)
    {
        var id = $"{copy.PartId}-{copy.Grade}";
        var title = PanelLook.Text();
        title.Text = name;
        title.VerticalAlignment = VerticalAlignment.Center;
        var count = PanelLook.Text();
        count.Name = $"count-{id}";
        count.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(count, 1);

        var line = new Border
        {
            Name = $"stock-{id}",
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 8, Children = { title, count } },
        };
        line.Classes.Add(PanelLook.Row);
        line.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(line).Properties.IsLeftButtonPressed)
                context.TakeInHand(copy, e);
        };
        return line;
    }
}
