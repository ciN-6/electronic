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
/// The workbench under its power switch, and beside it the Parts list while the game mode sets no limit on parts.
/// </summary>
internal sealed partial class MainWindow : Window
{
    /// <summary>How long a refusal stays on screen.</summary>
    public static readonly TimeSpan RefusalTime = TimeSpan.FromSeconds(3);

    /// <summary>How long what happened to a running build stays on screen.</summary>
    public static readonly TimeSpan NoticeTime = TimeSpan.FromSeconds(6);

    private readonly ILogicChannels _logic;
    private readonly MessageFormatter _formatter;
    private readonly TimeProvider _time;
    private readonly IReadOnlyList<PartLine> _lines;
    private long _refusedAt;
    private readonly List<(string Text, long At)> _notices = [];
    private bool _powered;

    public MainWindow(
        ILogicChannels logic, Playthrough playthrough, MessageFormatter formatter, TimeProvider time, Action<string> log)
    {
        InitializeComponent();
        _logic = logic;
        _formatter = formatter;
        _time = time;
        Title = formatter.Format(new("app.title"));
        PartsTitle.Text = formatter.Format(new("app.parts-list"));
        _lines = PartLine.Of(playthrough.Parts, formatter);
        PartsList.ItemsSource = _lines;
        Workbench.Attach(new WorkbenchState(logic, playthrough.Parts, Refuse), formatter, time, log);
        Workbench.Refreshed += ShowHand;
        PowerSwitch.Content = formatter.Format(new("app.power"));
        PowerSwitch.Click += (_, _) => SwitchPower();

        PartsList.PointerPressed += OnListPressed;
        PartsList.PointerMoved += (_, e) => Workbench.Move(e, LineAt(e));
        PartsList.PointerReleased += OnListReleased;
        PartsList.PointerCaptureLost += (_, _) => Workbench.CaptureLost();

        FrameLoop = new(this, OnFrame);
        Opened += (_, _) => FrameLoop.Start();
        Closed += (_, _) => FrameLoop.Stop();
    }

    public FrameLoop FrameLoop { get; }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        e.Handled |= Workbench.HandleKeyDown(e.Key);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        Workbench.HandleKeyUp(e.Key);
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
                case LogicFailed failed:
                    FailureText.Text = _formatter.Format(failed.Reason);
                    Failure.IsVisible = true;
                    PowerSwitch.IsEnabled = false;
                    Workbench.End();
                    break;
            }
        }

        if (_logic.TryTakeSnapshot(out var snapshot))
        {
            PartsPanel.IsVisible = !snapshot.Available.HasLimit;
            PowerSwitch.IsChecked = _powered = snapshot.Run is not null;
            Workbench.Show(snapshot.Build, snapshot.Run);
        }

        Workbench.Animate();

        if (Refusal.IsVisible && _time.GetElapsedTime(_refusedAt) >= RefusalTime)
            Refusal.IsVisible = false;
        if (_notices.RemoveAll(notice => _time.GetElapsedTime(notice.At) >= NoticeTime) > 0)
            ShowNotices();

        if (WindowState != WindowState.Minimized)
            _logic.RequestSnapshot();
    }

    private void Refuse(Message reason)
    {
        RefusalText.Text = _formatter.Format(reason);
        Refusal.IsVisible = true;
        _refusedAt = _time.GetTimestamp();
    }

    private void Notify(Message reason)
    {
        // One said again, such as for two LEDs that burn out together, only starts its time over.
        var text = _formatter.Format(reason);
        _notices.RemoveAll(notice => notice.Text == text);
        _notices.Add((text, _time.GetTimestamp()));
        ShowNotices();
    }

    /// <summary>One line for each, the last one below, so that none hides another.</summary>
    private void ShowNotices()
    {
        NoticeText.Text = string.Join('\n', _notices.Select(notice => notice.Text));
        Notice.IsVisible = _notices.Count > 0;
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
