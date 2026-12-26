using Avalonia;
using Avalonia.Controls;
using Electronic.Contract;
using Electronic.Contract.Panels;

namespace TestPanels;

/// <summary>Throws on demand: on a click, when told the state changed, and while it is laid out.</summary>
public sealed class FaultyPanel : IPanel
{
    public string TitleKey => "test-panels.faulty";

    public DrawerSide DefaultDrawer => DrawerSide.Bottom;

    public bool IsAvailable(IPlaythroughState state) => true;

    public Control CreateView(IPanelContext context)
    {
        var armed = false;
        context.StateChanged += () =>
        {
            if (armed)
                throw new InvalidOperationException("state callback failed");
        };

        var body = new WrapPanel { Name = "faulty-body", ItemSpacing = 8, LineSpacing = 8, Margin = new(8) };
        body.Children.Add(Widgets.Button("faulty-click", "Fail on a click", () => throw new InvalidOperationException("click failed")));
        body.Children.Add(Widgets.Button("faulty-state", "Fail on a change", () =>
        {
            armed = true;
            context.Send(new AddTally(1));
        }));
        body.Children.Add(Widgets.Button("faulty-layout", "Fail in layout", () => body.Children.Add(new Unmeasurable())));
        body.Children.Add(Widgets.Restless("faulty-wheel", wheel: true));
        body.Children.Add(Widgets.Restless("faulty-move", wheel: false));
        return body;
    }

    private sealed class Unmeasurable : Control
    {
        protected override Size MeasureOverride(Size availableSize) => throw new InvalidOperationException("layout failed");
    }
}
