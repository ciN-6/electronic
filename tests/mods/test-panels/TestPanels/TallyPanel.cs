using Avalonia.Controls;
using Avalonia.Media;
using Electronic.Contract;
using Electronic.Contract.Panels;

namespace TestPanels;

/// <summary>A count, a field, and the program's help: a part drawn, taken in hand and shown.</summary>
public sealed class TallyPanel : IPanel
{
    public string TitleKey => "test-panels.tally";

    public DrawerSide DefaultDrawer => DrawerSide.Left;

    public bool IsAvailable(IPlaythroughState state) => true;

    public Control CreateView(IPanelContext context)
    {
        var count = new TextBlock { Name = "tally-count" };
        var heard = 0;
        var hand = new TextBlock { Name = "tally-hand" };
        void Show()
        {
            var state = context.State.Find<TallyState>()!;
            count.Text = context.Text(new("test-panels.count", MessageArgument.Number("count", state.Count)));
            count.Tag = heard;
        }

        context.StateChanged += () =>
        {
            heard++;
            Show();
        };
        context.HandChanged += () => hand.Text = context.InHand?.PartId ?? "";
        Show();

        var take = new Border
        {
            Name = "tally-take",
            Height = 48,
            Background = Brushes.Transparent,
            Child = context.DrawPart("breadboard"),
        };
        take.PointerPressed += (_, e) => context.TakeInHand(new("breadboard", PartData.StandardGradeId), e);

        return new StackPanel
        {
            Spacing = 8,
            Margin = new(8),
            Children =
            {
                count,
                new TextBox { Name = "tally-note" },
                Widgets.Button("tally-add", "Add one", () => context.Send(new AddTally(1))),
                Widgets.Button("tally-fit", "Fit the gauge", () => context.Send(
                    new FitGauge(!context.State.Find<TallyState>()!.IsGaugeFitted))),
                take,
                hand,
                Widgets.Button("tally-show", "Show the first part", () => context.ShowOnWorkbench(context.State.Build.Parts[0].Id)),
                Widgets.Failing("tally-fail"),
                Widgets.Deferred("tally-later"),
            },
        };
    }
}
