using Electronic.Contract;
using Electronic.Contract.Panels;

namespace TestPanels;

public sealed class PanelsMod : IModClass
{
    public void Register(IModRegistry registry)
    {
        registry.Add(HostPoints.SavedStates, "test-panels", new SavedStateData(context => new Tally(context)));
        registry.Add(PanelPoints.Panels, "tally", new TallyPanel());
        registry.Add(PanelPoints.Panels, "gauge", new GaugePanel());
        registry.Add(PanelPoints.Panels, "faulty", new FaultyPanel());
        registry.Add(PanelPoints.Panels, "fragile", new FragilePanel());
    }
}
