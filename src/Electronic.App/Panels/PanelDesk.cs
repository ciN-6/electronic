using Electronic.App.Drawers;
using Electronic.Contract;
using Electronic.Contract.Panels;
using Electronic.Host.Logic;
using Electronic.Host.Mods;
using Electronic.Host.Saves;

namespace Electronic.App.Panels;

/// <summary>
/// The panels of one playthrough: which of them it has, what each view hears, and what becomes of one that throws
/// (ADR-0027).
/// </summary>
internal sealed class PanelDesk
{
    private readonly LoadedMods _mods;
    private readonly MessageFormatter _formatter;
    private readonly Action<string> _log;
    private readonly List<PanelHost> _hosts = [];
    private readonly Dictionary<string, string> _titles = new(StringComparer.Ordinal);
    private PartCopy? _inHand;

    public PanelDesk(
        LoadedMods mods, MessageFormatter formatter, IPanelWorkbench workbench, DesktopLayout? layout, Action<string> log)
    {
        _mods = mods;
        _formatter = formatter;
        _log = log;
        Workbench = workbench;

        List<(string, DrawerSide)> places = [];
        List<(PanelHost, Exception)> broken = [];
        foreach (var (id, panel) in mods.Items(PanelPoints.Panels).Select(item => (item.Id, item.Item)))
        {
            var host = new PanelHost(this, id, panel);
            _hosts.Add(host);
            var side = DrawerSide.Left;
            _titles[id] = id;
            try
            {
                side = Enum.IsDefined(panel.DefaultDrawer) ? panel.DefaultDrawer : DrawerSide.Left;
                _titles[id] = formatter.Format(new(panel.TitleKey));
            }
            catch (Exception error)
            {
                broken.Add((host, error));
            }

            places.Add((id, side));
        }

        Model = new(places, layout);
        foreach (var (host, error) in broken)
            Fail(host, error);
    }

    public DrawersModel Model { get; }

    public IPanelWorkbench Workbench { get; }

    /// <summary>Null until the logic first said it.</summary>
    public IPlaythroughState? State { get; private set; }

    public PanelHost Host(string id) => _hosts.Single(host => host.Id == id);

    public string Title(string id) => _titles[id];

    public string Text(Message message) => _formatter.Format(message);

    /// <summary>The text of a document of the mods, in the program's language; null when none brings it.</summary>
    public string? Document(string document) => _mods.Documents.GetValueOrDefault("en")?.GetValueOrDefault(document);

    public IReadOnlyList<ModItem<T>> Items<T>(ExtensionPoint<T> point) => _mods.Items(point);

    public PanelContext NewContext(PanelHost host) => new(this, host);

    public string ModName(IPanel panel) =>
        _mods.Mods.FirstOrDefault(mod => mod.Manifest.Id == PanelBlame.Mod(panel.GetType()))?.Manifest.Name ?? "?";

    /// <summary>What the playthrough has now; a snapshot like the last one says nothing to anyone.</summary>
    public void Show(Snapshot snapshot)
    {
        var seen = (snapshot.Summary, snapshot.Available, snapshot.Run is not null, snapshot.States);
        if (State is not null && seen.Equals(_seen))
            return;

        _seen = seen;
        State = snapshot.ToState();
        foreach (var host in _hosts)
        {
            host.Context?.StateMoved();
            Ask(host);
        }

        Catch();
    }

    public void ShowHand()
    {
        if (Workbench.InHand == _inHand)
            return;

        _inHand = Workbench.InHand;
        foreach (var host in _hosts)
            host.Context?.HandMoved();
        Catch();
    }

    public void ShowPointed()
    {
        foreach (var host in _hosts)
            host.Context?.PointedMoved();
        Catch();
    }

    /// <summary>Makes the views of the panels on screen, and tells them what is due to them.</summary>
    public void Catch()
    {
        if (State is null)
            return;

        foreach (var host in _hosts)
        {
            if (Model.IsShown(host.Id))
                host.Show();
        }
    }

    public void Fail(PanelHost host, Exception error)
    {
        _log(error.ToString());
        host.Fail(error);
    }

    public void Remade(PanelHost host)
    {
        if (State is not null)
            Ask(host);
        Catch();
    }

    /// <summary>Shows in its tab what a panel threw and the dispatcher caught.</summary>
    /// <param name="source">Where the input being handled was, if one was.</param>
    /// <returns>False when it cannot tell which panel it was.</returns>
    public bool Blame(Exception error, object? source)
    {
        if (PanelBlame.Find(error, _hosts, source, _mods.Mods) is not { } host)
            return false;

        // Already showing an error: this one is only logged.
        if (!host.HasFailed)
            host.Fail(error);
        return true;
    }

    private (BuildSummary, AvailableParts, bool, ModStates) _seen;

    // One whose answer fails keeps its tab, where its error shows.
    private void Ask(PanelHost host)
    {
        var available = true;
        try
        {
            if (!host.HasFailed)
                available = host.Panel.IsAvailable(State!);
        }
        catch (Exception error)
        {
            Fail(host, error);
        }

        Model.SetAvailable(host.Id, available);
    }
}
