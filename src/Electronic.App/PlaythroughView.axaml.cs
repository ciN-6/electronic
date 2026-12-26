using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Electronic.App.Workbenches;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Logic;

namespace Electronic.App;

/// <summary>
/// An open playthrough: the workbench under its power switch, and beside it the Parts list while the game mode sets no
/// limit on parts. Its frames run while it is shown.
/// </summary>
internal sealed partial class PlaythroughView : UserControl, IScreen
{
    private readonly ILogicChannels _logic;
    private readonly MessageFormatter _formatter;
    private readonly TimeProvider _time;
    private readonly IReadOnlyList<PartLine> _lines;
    private readonly Action<LogicEvent> _heard;
    private long _refusedAt;
    private readonly List<(string Text, long At)> _notices = [];
    private bool _powered;

    // The one about the ghosts, which stays as long as one does; null when there is none.
    private string? _ghostNotice;

    /// <param name="menu">Called when the player asks for the main menu.</param>
    /// <param name="heard">
    /// Told what ends the playthrough, or keeps it from being saved: <see cref="PlaythroughLeft"/>,
    /// <see cref="SaveRefused"/> and <see cref="LogicFailed"/>.
    /// </param>
    public PlaythroughView(
        ILogicChannels logic, Playthrough playthrough, MessageFormatter formatter, TimeProvider time, Action<string> log,
        Action menu, Action<LogicEvent> heard)
    {
        _heard = heard;
        InitializeComponent();
        _logic = logic;
        _formatter = formatter;
        _time = time;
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
    }

    /// <summary>Null until shown.</summary>
    public FrameLoop FrameLoop { get; private set; } = null!;

    public bool Press(Key key) => Workbench.HandleKeyDown(key);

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
