using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Electronic.App.Explanations;
using Electronic.App.Look;
using Electronic.App.Panels;
using Electronic.Contract.Panels;
using Electronic.Host.Mods;
using Avalonia.VisualTree;
using Electronic.App.Workbenches;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Logic;

namespace Electronic.App;

/// <summary>
/// An open playthrough: the workbench under its power switch, the drawers of the mods' panels around it, and beside them
/// the Parts list while the game mode sets no limit on parts. Its frames run while it is shown.
/// </summary>
internal sealed partial class PlaythroughView : UserControl, IScreen, IPanelWorkbench
{
    private readonly ILogicChannels _logic;
    private readonly MessageFormatter _formatter;
    private readonly TimeProvider _time;
    private readonly IReadOnlyList<PartLine> _lines;
    private readonly Action<LogicEvent> _heard;
    private long _refusedAt;
    private readonly List<(string Text, long At)> _notices = [];
    private readonly List<(string Text, long At)> _announcements = [];
    private bool _powered;
    private readonly Action<string> _log;
    private readonly IReadOnlyDictionary<string, PartData> _parts;

    private string? _pointedPart;

    // Null when no mod brings a panel.
    private readonly PanelDesk? _desk;

    // The part a drag out of a panel carries, and the control it was pressed on.
    private (PartLine Line, Visual? From)? _carried;

    // Where the input being handled was, which tells apart the panels of a mod when one throws.
    private object? _inputSource;
    private bool _forgetting;
    private readonly Action _forget;

    // The one about the ghosts, which stays as long as one does; null when there is none.
    private string? _ghostNotice;

    /// <param name="menu">Called when the player asks for the main menu.</param>
    /// <param name="heard">
    /// Told what ends the playthrough, or keeps it from being saved: <see cref="PlaythroughLeft"/>,
    /// <see cref="SaveRefused"/> and <see cref="LogicFailed"/>.
    /// </param>
    public PlaythroughView(
        ILogicChannels logic, Playthrough playthrough, MessageFormatter formatter, TimeProvider time, Action<string> log,
        Action menu, Action<LogicEvent> heard, LoadedMods? mods = null)
    {
        _heard = heard;
        _forget = () => (_inputSource, _forgetting) = (null, false);
        InitializeComponent();
        _logic = logic;
        _formatter = formatter;
        _time = time;
        _log = log;
        _parts = playthrough.Parts.ToDictionary(part => part.Id, StringComparer.Ordinal);
        PartsTitle.Text = formatter.Format(new("app.parts-list"));
        _lines = PartLine.Of(playthrough.Parts, formatter);
        PartsList.ItemsSource = _lines;
        Workbench.Attach(new WorkbenchState(logic, playthrough.Parts, Refuse), formatter, time, log);
        Workbench.Refreshed += ShowHand;
        PowerSwitch.Content = formatter.Format(new("app.power"));
        PowerSwitch.Click += (_, _) => SwitchPower();
        MainMenu.Content = formatter.Format(new("app.main-menu"));
        MainMenu.Click += (_, _) => menu();

        PartsList.PointerPressed += OnListPressed;
        PartsList.PointerMoved += (_, e) => Workbench.Move(e, LineAt(e));
        PartsList.PointerReleased += OnListReleased;
        PartsList.PointerCaptureLost += (_, _) => Workbench.CaptureLost();

        // A field of a panel gives the keys back once the player is on the workbench again.
        Workbench.AddHandler(
            PointerPressedEvent, (_, _) => TopLevel.GetTopLevel(this)?.FocusManager?.Focus(null),
            RoutingStrategies.Tunnel, handledEventsToo: true);

        if (mods?.Items(PanelPoints.Panels).Count > 0)
        {
            var desk = _desk = new(mods, formatter, this, playthrough.Layout, log);
            AddHandler(PointerPressedEvent, Follow, RoutingStrategies.Tunnel, handledEventsToo: true);
            AddHandler(PointerReleasedEvent, Follow, RoutingStrategies.Tunnel, handledEventsToo: true);
            AddHandler(KeyDownEvent, Follow, RoutingStrategies.Tunnel, handledEventsToo: true);
            AddHandler(TextInputEvent, Follow, RoutingStrategies.Tunnel, handledEventsToo: true);
            AddHandler(PointerMovedEvent, Follow, RoutingStrategies.Tunnel, handledEventsToo: true);
            AddHandler(PointerWheelChangedEvent, Follow, RoutingStrategies.Tunnel, handledEventsToo: true);
            Workbench.Refreshed += _ => desk.ShowHand();
            Desktop.Attach(desk);
            Desktop.Kept += () => Workbench.State.Send(number => new KeepLayout(number, desk.Model.ToLayout()));
            desk.Model.Changed += ShowViewMenu;
            PaletteBrushes.AddControls(ViewMenu.Resources);
            ViewItems.Header = formatter.Format(new("app.view-menu"));
            ShowViewMenu();
        }
    }

    /// <summary>Null until shown.</summary>
    public FrameLoop FrameLoop { get; private set; } = null!;

    // Not while the player types in a field of a panel.
    public bool Press(Key key) =>
        TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not TextBox && Workbench.HandleKeyDown(key);

    /// <summary>Shows in its tab what a panel threw and the dispatcher caught.</summary>
    /// <returns>False when it cannot tell which panel it was, if one.</returns>
    public bool Blame(Exception error) => _desk?.Blame(error, _inputSource) == true;

    PartCopy? IPanelWorkbench.InHand =>
        Workbench.State.Hand is { Part: { } part, Grade: var grade } ? new(part.Id, grade) : null;

    void IPanelWorkbench.Send(object command) => Workbench.State.Send(number => new ModCommand(number, command));

    Control IPanelWorkbench.DrawPart(string partId) =>
        _parts.TryGetValue(partId, out var part) ? new PartView(part, _formatter, _log) : new Panel();

    Control IPanelWorkbench.Explanation(string document, string? markdown, ExplanationSections? sections) => markdown is null
        ? new TextBlock
        {
            Text = _formatter.Format(new("app.explanation-missing", MessageArgument.Raw("document", document))),
            TextWrapping = TextWrapping.Wrap,
            Margin = new(12, 10),
        }
        : new ExplanationView(
            ExplanationReader.Read(markdown, id => _parts.TryGetValue(id, out var part) ? part.Pins.Count : null),
            _formatter.Format, Hover, Follow, sections);

    string? IPanelWorkbench.PointedPart => _pointedPart;

    // A link under the pointer lights what it names: on the workbench, in the Parts list and in the panels that list parts.
    private void Hover(ReferenceTarget? target)
    {
        Workbench.Hover(target);
        if (_pointedPart != target?.PartId)
        {
            _pointedPart = target?.PartId;
            _desk!.ShowPointed();
        }

        foreach (var line in _lines)
            line.IsPointed = line.Choice.Part.Id == target?.PartId;
    }

    private void Follow(ReferenceTarget target) => Workbench.Show(target);

    void IPanelWorkbench.TakeInHand(PartCopy copy, PointerPressedEventArgs? pressed)
    {
        if (!_parts.TryGetValue(copy.PartId, out var part) || part.FindGrade(copy.Grade) is null)
            return;

        if (pressed is null)
        {
            Workbench.Take(part, copy.Grade);
            return;
        }

        if (!pressed.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        var line = new PartLine(new(part, copy.Grade), "");
        _carried = (line, pressed.Source as Visual);
        pressed.Pointer.Capture(this);
        Workbench.Press(pressed, line);
        pressed.Handled = true;
    }

    void IPanelWorkbench.ShowOnWorkbench(int partId) => Workbench.PointAt(partId);

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_carried is not null && e.Pointer.Captured == this)
            Workbench.Move(e, CarriedAt(e));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_carried is null || e.Pointer.Captured != this)
            return;

        Workbench.Release(e, CarriedAt(e));
        _carried = null;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_carried is null || e.Source != this)
            return;

        _carried = null;
        Workbench.CaptureLost();
    }

    // The line carried while the pointer is still on what was pressed, where a release puts it back.
    private PartLine? CarriedAt(PointerEventArgs e) =>
        _carried is (var line, { } from) && TopLevel.GetTopLevel(from) is not null
            && new Rect(from.Bounds.Size).Contains(e.GetPosition(from))
            ? line
            : null;

    private void Follow(object? sender, RoutedEventArgs e)
    {
        _inputSource = e.Source;
        // One post for all that comes before it runs: the pointer moves many times a frame.
        if (_forgetting)
            return;

        _forgetting = true;
        Dispatcher.UIThread.Post(_forget, DispatcherPriority.Background);
    }

    private void ShowViewMenu()
    {
        var model = _desk!.Model;
        ViewItems.ItemsSource = model.Available.Select(id =>
        {
            var item = new MenuItem
            {
                Name = $"view-{id}",
                Header = _desk.Title(id),
                ToggleType = MenuItemToggleType.CheckBox,
                IsChecked = !model.IsClosed(id),
            };
            item.Click += (_, _) =>
            {
                if (model.IsClosed(id))
                    Desktop.Open(id);
                else
                    Desktop.Close(id);
            };
            return item;
        }).ToList();
        ViewMenu.IsVisible = model.Available.Count > 0;
    }

    public void Release(Key key) => Workbench.HandleKeyUp(key);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        FrameLoop = new(TopLevel.GetTopLevel(this)!, OnFrame);
        FrameLoop.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        FrameLoop.Stop();
    }

    /// <summary>A right click empties the hand wherever it is, not only on the workbench and the Parts list.</summary>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.Handled || !e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
            return;

        Workbench.Press(e);
        Workbench.Release(e);
        e.Handled = true;
    }

    private void OnFrame()
    {
        while (_logic.TryTakeEvent(out var logicEvent))
        {
            switch (logicEvent)
            {
                case CommandRefused refused:
                    Refuse(refused.Reason);
                    break;
                case Announced announced:
                    _announcements.Add((_formatter.Format(announced.Announcement), _time.GetTimestamp()));
                    ShowAnnouncements();
                    break;
                case PartBurntOut burnt:
                    Notify(burnt.Reason);
                    Workbench.Smoke(burnt.Id);
                    break;
                case PowerCut cut:
                    Notify(cut.Reason);
                    break;
                case PlaythroughLeft or SaveRefused or LogicFailed:
                    _heard(logicEvent);
                    // It may have closed the playthrough, whose logic is then gone.
                    if (TopLevel.GetTopLevel(this) is null)
                        return;
                    break;
            }
        }

        if (_logic.TryTakeSnapshot(out var snapshot))
        {
            PartsPanel.IsVisible = !snapshot.Available.HasLimit;
            PowerSwitch.IsChecked = _powered = snapshot.Run is not null;
            Workbench.Show(snapshot.Build, snapshot.Run);
            _desk?.Show(snapshot);
            if (_ghostNotice is not null && !snapshot.Build.HasGhosts)
            {
                _ghostNotice = null;
                ShowNotices();
            }
        }

        Workbench.Animate();

        if (Refusal.IsVisible && _time.GetElapsedTime(_refusedAt) >= MainWindow.RefusalTime)
            Refusal.IsVisible = false;
        if (_notices.RemoveAll(notice => _time.GetElapsedTime(notice.At) >= MainWindow.NoticeTime) > 0)
            ShowNotices();
        if (_announcements.RemoveAll(each => _time.GetElapsedTime(each.At) >= MainWindow.AnnouncementTime) > 0)
            ShowAnnouncements();

        if (TopLevel.GetTopLevel(this) is not Window { WindowState: WindowState.Minimized })
            _logic.RequestSnapshot();
    }

    private void Refuse(Message reason)
    {
        RefusalText.Text = _formatter.Format(reason);
        Refusal.IsVisible = true;
        _refusedAt = _time.GetTimestamp();
    }

    /// <summary>Says for a while what happened to the build or to its file.</summary>
    public void Notify(Message reason)
    {
        // One said again, such as for two LEDs that burn out together, only starts its time over.
        var text = _formatter.Format(reason);
        _notices.RemoveAll(notice => notice.Text == text);
        _notices.Add((text, _time.GetTimestamp()));
        ShowNotices();
    }

    /// <summary>Says why parts are ghosts, until the last of them is removed.</summary>
    public void NotifyGhosts(Message notice)
    {
        _ghostNotice = _formatter.Format(notice);
        ShowNotices();
    }

    /// <summary>One line for each, the last one below, so that none hides another.</summary>
    private void ShowNotices()
    {
        IEnumerable<string> lines = _notices.Select(notice => notice.Text);
        if (_ghostNotice is not null)
            lines = lines.Prepend(_ghostNotice);
        NoticeText.Text = string.Join('\n', lines);
        Notice.IsVisible = NoticeText.Text.Length > 0;
    }

    private void ShowAnnouncements()
    {
        AnnouncementText.Text = string.Join('\n', _announcements.Select(each => each.Text));
        Announcement.IsVisible = _announcements.Count > 0;
    }

    private void SwitchPower()
    {
        var on = !_powered;
        // The switch shows what the logic says, not what was asked of it.
        PowerSwitch.IsChecked = _powered;
        Workbench.State.Send(number => new SwitchPower(number, on));
    }

    private void ShowHand(Hand hand)
    {
        foreach (var line in _lines)
            line.IsInHand = line.Choice.Part == hand.Part && line.Choice.Grade == hand.Grade;
    }

    private void OnListPressed(object? sender, PointerPressedEventArgs e)
    {
        if (LineAt(e) is not { } line)
            return;

        // The list keeps the pointer while a part is dragged out of it.
        e.Pointer.Capture(PartsList);
        Workbench.Press(e, line);
        e.Handled = true;
    }

    private void OnListReleased(object? sender, PointerReleasedEventArgs e)
    {
        Workbench.Release(e, LineAt(e));
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    private PartLine? LineAt(PointerEventArgs e) =>
        (this.InputHitTest(e.GetPosition(this)) as Visual)?.GetSelfAndVisualAncestors()
            .Select(visual => (visual as StyledElement)?.DataContext)
            .OfType<PartLine>().FirstOrDefault();
}
