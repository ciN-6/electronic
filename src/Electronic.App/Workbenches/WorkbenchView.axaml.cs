using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Electronic.App.Explanations;
using Electronic.App.Workbenches.Gestures;
using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Logic;

namespace Electronic.App.Workbenches;

/// <summary>
/// The workbench on screen: it hands the pointer and the keys to the gestures, and draws what they and the build come to.
/// </summary>
/// <remarks>Brought over from WorkbenchView.axaml.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed partial class WorkbenchView : UserControl
{
    private WorkbenchState? _state;
    private Placer? _placer;
    private GestureDispatcher? _gestures;
    private bool _spaceHeld;
    // Whether Alt is held, which turns the Net trace on while the pointer is over the workbench.
    private bool _altHeld;
    // The Nets of the layout last traced.
    private NetTopology? _nets;
    private TopLevel? _top;
    private TimeProvider _time = TimeProvider.System;
    private RunState? _run;

    // When each part still smoking burnt out, by its id.
    private readonly Dictionary<int, long> _burntAt = [];

    // Where the pointer last was over the viewport.
    private Point? _pointerAt;

    public WorkbenchView()
    {
        InitializeComponent();
        Viewport.PointerPressed += OnPointerPressed;
        Viewport.PointerMoved += (_, e) => Move(e);
        Viewport.PointerReleased += (_, e) =>
        {
            Release(e);
            e.Pointer.Capture(null);
            e.Handled = true;
        };
        Viewport.PointerCaptureLost += (_, _) => CaptureLost();
        Viewport.PointerExited += (_, _) =>
        {
            _pointerAt = null;
            if (_state is { } state && _gestures is { IsActive: false })
                state.Hand.At = null;
            Refresh();
        };
        Viewport.PointerWheelChanged += OnPointerWheelChanged;
    }

    /// <summary>After what is shown was drawn anew, with the hand as it now is.</summary>
    public event Action<Hand>? Refreshed;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // Alt is followed whatever has the focus.
        _top = TopLevel.GetTopLevel(this)!;
        _top.AddHandler(KeyDownEvent, OnAltKey, RoutingStrategies.Tunnel, handledEventsToo: true);
        _top.AddHandler(KeyUpEvent, OnAltKey, RoutingStrategies.Tunnel, handledEventsToo: true);
        if (_top is Window window)
            window.Deactivated += OnDeactivated;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        // Kept from the attachment: once detached, the view has no top level to ask for.
        _top!.RemoveHandler(KeyDownEvent, OnAltKey);
        _top.RemoveHandler(KeyUpEvent, OnAltKey);
        if (_top is Window window)
            window.Deactivated -= OnDeactivated;
        _top = null;
    }

    public WorkbenchState State => _state ?? throw new InvalidOperationException("The workbench has no state yet.");

    public void Attach(WorkbenchState state, MessageFormatter formatter, TimeProvider time, Action<string> log)
    {
        _state = state;
        _time = time;
        _placer = new(state);
        _gestures = GestureDispatcher.For(state, _placer);
        DrawingFailed Failed(string said) => (data, error) => log(formatter.Format(new(
            said, MessageArgument.Raw("part", data.Id),
            MessageArgument.Raw("type", error.GetType().Name), MessageArgument.Raw("message", error.Message))));
        Build.Attach(formatter, Failed("app.drawing-failed"));
        Lights.Attach(formatter, Failed("app.light-failed"));
        PreviewParts.Attach(formatter, Failed("app.drawing-failed"));
        Smokes.Attach(formatter);
        Effects.Attach(formatter);
        Refresh();
    }

    public void Show(BuildState build, RunState? run)
    {
        // Switching off ends the smoke.
        if (_run is not null && run is null)
            _burntAt.Clear();
        _run = run;
        if (_state?.Show(build) == true)
            Refresh();
        else if (_state is { } state)
            Lights.Show(state.Layout, run, state.Camera.Zoom);
    }

    /// <summary>A part burnt out just now: its smoke starts.</summary>
    public void Smoke(int id) => _burntAt[id] = _time.GetTimestamp();

    /// <summary>One frame of what moves by itself: the smoke.</summary>
    public void Animate()
    {
        if (_state is not { } state)
            return;

        List<Smoke> smokes = [];
        foreach (var (id, burntAt) in _burntAt.ToArray())
        {
            var age = _time.GetElapsedTime(burntAt).TotalSeconds;
            if (age < BurnOutPainter.SmokeSeconds)
                smokes.Add(new(id, age));
            else
                _burntAt.Remove(id);
        }

        Smokes.Show(state.Layout, smokes, state.Camera.Zoom);
    }

    public void Press(PointerEventArgs e, PartLine? line = null)
    {
        _gestures?.Press(Input(e, Changed(e), line));
        Refresh();
    }

    public void Move(PointerEventArgs e, PartLine? line = null)
    {
        if (_state is not { } state || _gestures is null)
            return;

        var buttons = e.GetCurrentPoint(Viewport).Properties;
        var key = buttons.IsRightButtonPressed ? PointerKey.Right
            : buttons.IsMiddleButtonPressed ? PointerKey.Middle
            : PointerKey.Left;
        var input = Input(e, key, line);
        _pointerAt = input.IsOverWorkbench ? new Point(input.X, input.Y) : null;
        state.Hand.At = input.IsOverWorkbench ? input.At : null;
        _gestures.Move(input);
        Refresh();
    }

    public void Release(PointerEventArgs e, PartLine? line = null)
    {
        _gestures?.Release(Input(e, Changed(e), line));
        Refresh();
    }

    public void CaptureLost()
    {
        _gestures?.Cancel();
        Refresh();
    }

    public bool HandleKeyDown(Key key)
    {
        switch (key)
        {
            case Key.Delete: _gestures?.Delete(); break;
            case Key.Escape: _gestures?.Escape(); break;
            case Key.Space: _spaceHeld = true; break;
            default: return false;
        }

        Refresh();
        return true;
    }

    public void HandleKeyUp(Key key)
    {
        if (key == Key.Space)
            _spaceHeld = false;
    }

    /// <summary>Puts a part in the hand, with no gesture: a panel asked for it.</summary>
    public void Take(PartData part, string grade)
    {
        State.Hand.Take(part, grade);
        Refresh();
    }

    /// <summary>Brings a part to the middle and outlines it; nothing for one that is not placed.</summary>
    public void PointAt(int partId) => PointAt(new Pointing([partId]));

    /// <summary>
    /// Brings the first placed part a link names to the middle and outlines them all, or that pin of each; nothing when
    /// none is placed.
    /// </summary>
    public void Show(ReferenceTarget target) => PointAt(Placed(target));

    /// <summary>Outlines what the link under the pointer names, without moving the view; none when it left.</summary>
    public void Hover(ReferenceTarget? target)
    {
        State.Hovering = target is null ? null : Placed(target);
        Refresh();
    }

    private Pointing Placed(ReferenceTarget target) =>
        new([.. State.Layout.Parts.Where(part => part.Data.Id == target.PartId).Select(part => part.Part.Id)], target.Pin);

    private void PointAt(Pointing pointing)
    {
        if (pointing.Parts.Count == 0 || State.Layout.Part(pointing.Parts[0]) is not { } first)
            return;

        State.PointedAt = pointing;
        var at = pointing.Pin is { } pin ? first.Pins[pin - 1] : first.Bounds.Centre;
        State.Camera.CentreOn(at, Viewport.Bounds.Width, Viewport.Bounds.Height);
        Refresh();
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        State.PointedAt = null;
        e.Pointer.Capture(Viewport);
        Press(e);
        e.Handled = true;
    }

    private void OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (_state is not { } state)
            return;

        var at = e.GetPosition(Viewport);
        state.Camera.ZoomAround(e.Delta.Y, at.X, at.Y);
        state.Hand.At = state.Camera.ToWorkbench(at.X, at.Y);
        Refresh();
        e.Handled = true;
    }

    private PointerKey Changed(PointerEventArgs e) => e.GetCurrentPoint(Viewport).Properties.PointerUpdateKind switch
    {
        PointerUpdateKind.RightButtonPressed or PointerUpdateKind.RightButtonReleased => PointerKey.Right,
        PointerUpdateKind.MiddleButtonPressed or PointerUpdateKind.MiddleButtonReleased => PointerKey.Middle,
        _ => PointerKey.Left,
    };

    private void OnAltKey(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.LeftAlt or Key.RightAlt))
            return;

        // Handled, or releasing Alt would give the next keys to a menu: the window's own on Windows.
        e.Handled = true;
        _altHeld = e.RoutedEvent == KeyDownEvent;
        Refresh();
    }

    /// <summary>The release of Alt goes to whatever took the focus, as after Alt+Tab.</summary>
    private void OnDeactivated(object? sender, EventArgs e)
    {
        _altHeld = false;
        Refresh();
    }

    private PointerInput Input(PointerEventArgs e, PointerKey key, PartLine? line)
    {
        _altHeld = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        var at = e.GetPosition(Viewport);
        return new(
            key, at.X, at.Y, State.Camera.ToWorkbench(at.X, at.Y), new Rect(Viewport.Bounds.Size).Contains(at),
            e.KeyModifiers.HasFlag(KeyModifiers.Shift), _spaceHeld, line?.Choice);
    }

    /// <summary>Brings every layer up to what the state and the gestures now hold.</summary>
    private void Refresh()
    {
        if (_state is not { } state || _placer is null || _gestures is null)
            return;

        var camera = state.Camera;
        Layers.RenderTransform = new MatrixTransform(new Matrix(camera.Zoom, 0, 0, camera.Zoom, camera.PanX, camera.PanY));
        Build.Show(state.Layout, camera.Zoom);
        Lights.Show(state.Layout, _run, camera.Zoom);
        PreviewParts.Show(_gestures.Preview ?? _placer.Preview(), camera.Zoom);

        var pointing = state.Hovering ?? state.PointedAt;
        List<LaidPart> pointed = [.. (pointing?.Parts ?? []).Select(state.Layout.Part).OfType<LaidPart>()];
        PaintPoint? pointer = _pointerAt is { } p ? camera.ToWorkbench(p.X, p.Y) : null;
        Effects.Show(new(
            camera.Zoom,
            SelectionOutline(state),
            // Over a control, a press operates it: the hole under it is out of reach, but for a wire being drawn.
            pointer is { } over && state.Hand.Part is null
                && (_gestures.WireInProgress is not null || state.Layout.ControlAt(over) is null)
                ? state.Layout.ConnectionAt(over)?.At : null,
            _gestures.WireInProgress,
            pointer is { } named ? state.Layout.PinTagAt(named) : null)
        {
            Pointed = pointed.Count == 0 ? null
                : [.. pointed.Select(part => pointing!.Pin is { } pin ? Around(part.Pins[pin - 1]) : Outline(part))],
            PointedPins = pointing?.Pin is { } number
                ? [.. pointed.Select(part => new PinTag(part.Pins[number - 1], PinLabels.Tag(part.Data, number)))]
                : [],
            Trace = TraceAt(state, pointer),
        });
        Refreshed?.Invoke(state.Hand);
    }

    /// <summary>The Net trace follows Alt and the pointer, and is off with a part in hand or while a gesture changes the build.</summary>
    private NetTrace TraceAt(WorkbenchState state, PaintPoint? pointer)
    {
        if (!_altHeld || pointer is not { } at || state.Hand.Part is not null || _gestures!.IsChanging)
            return NetTrace.None;

        if (_nets?.Layout != state.Layout)
            _nets = new(state.Layout);
        return _nets.TraceAt(at);
    }

    private static IReadOnlyList<PaintPoint>? SelectionOutline(WorkbenchState state)
    {
        if (state.Selection.Item is not { } selected)
            return null;
        if (selected.IsWire)
            return state.Layout.Wires.FirstOrDefault(wire => wire.Wire.Id == selected.Id)?.Curve.Samples;
        return state.Layout.Part(selected.Id) is { } part ? Outline(part) : null;
    }

    private static IReadOnlyList<PaintPoint> Outline(LaidPart part) => Corners(part.Bounds.Inflate(20));

    private static IReadOnlyList<PaintPoint> Around(PaintPoint pin) => Corners(new(pin.X - 50, pin.Y - 50, 100, 100));

    private static IReadOnlyList<PaintPoint> Corners(PaintRectangle around)
    {
        PaintPoint topLeft = new(around.X, around.Y);
        return [topLeft, new(around.Right, around.Y), new(around.Right, around.Bottom), new(around.X, around.Bottom), topLeft];
    }
}
