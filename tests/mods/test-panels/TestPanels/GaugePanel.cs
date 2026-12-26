using Avalonia.Controls;
using Electronic.Contract;
using Electronic.Contract.Panels;

namespace TestPanels;

/// <summary>There only while the state says it is fitted.</summary>
public sealed class GaugePanel : IPanel
{
    public string TitleKey => "test-panels.gauge";

    public DrawerSide DefaultDrawer => DrawerSide.Right;

    public bool IsAvailable(IPlaythroughState state) => state.Find<TallyState>()?.IsGaugeFitted == true;

    public Control CreateView(IPanelContext context) => new StackPanel
    {
        Margin = new(8),
        Children = { new TextBox { Name = "gauge-note" } },
    };
}
