using Avalonia.Controls;
using Electronic.Contract;
using Electronic.Contract.Panels;

namespace TestPanels;

/// <summary>Throws the first time it is made, so that making it again succeeds.</summary>
public sealed class FragilePanel : IPanel
{
    private int _made;

    public string TitleKey => "test-panels.fragile";

    public DrawerSide DefaultDrawer => DrawerSide.Right;

    public bool IsAvailable(IPlaythroughState state) => true;

    public Control CreateView(IPanelContext context)
    {
        if (_made++ == 0)
            throw new InvalidOperationException("not ready");

        return new StackPanel { Margin = new(8), Children = { new TextBlock { Name = "fragile-ready", Text = "Ready" }, Widgets.Failing("fragile-fail") } };
    }
}
