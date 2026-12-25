using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Electronic.App.Workbenches.Gestures;
using Electronic.Contract;
using Electronic.Host.Builds;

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
    private bool _ended;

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

    public WorkbenchState State => _state ?? throw new InvalidOperationException("The workbench has no state yet.");

    public void Attach(WorkbenchState state, MessageFormatter formatter, Action<string> log)
    {
        _state = state;
        _placer = new(state);
        _gestures = GestureDispatcher.For(state, _placer);
        void Failed(PartData data, Exception error) => log(formatter.Format(new(
            "app.drawing-failed", MessageArgument.Raw("part", data.Id),
            MessageArgument.Raw("type", error.GetType().Name), MessageArgument.Raw("message", error.Message))));
        Build.Attach(formatter, Failed);
        PreviewParts.Attach(formatter, Failed);
        Effects.Attach(formatter);
        Refresh();
    }

    public void Show(BuildState build)
    {
        if (_state?.Show(build) == true)
            Refresh();
    }

    /// <summary>
    /// The playthrough is over: the gesture under way is given up, the hand emptied, and no more input is taken.
    /// </summary>
    public void End()
    {
        if (_state is not { } state)
            return;

        _gestures?.Cancel();
        state.Hand.Empty();
        state.Selection.Item = null;
        _pointerAt = null;
        _ended = true;
        Refresh();
    }

    public void Press(PointerEventArgs e, PartLine? line = null)
    {
        if (_ended)
            return;

        _gestures?.Press(Input(e, Changed(e), line));
        Refresh();
    }

    public void Move(PointerEventArgs e, PartLine? line = null)
    {
        if (_state is not { } state || _gestures is null || _ended)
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
        if (_ended)
            return;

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
        if (_ended)
            return false;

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

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Pointer.Capture(Viewport);
        Press(e);
        e.Handled = true;
    }

    private void OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (_state is not { } state || _ended)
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

    private PointerInput Input(PointerEventArgs e, PointerKey key, PartLine? line)
    {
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
        PreviewParts.Show(_gestures.Preview ?? _placer.Preview(), camera.Zoom);

        PaintPoint? pointer = _pointerAt is { } p ? camera.ToWorkbench(p.X, p.Y) : null;
        Effects.Show(new(
            camera.Zoom,
            SelectionOutline(state),
            pointer is { } over && state.Hand.Part is null ? state.Layout.ConnectionAt(over)?.At : null,
            _gestures.WireInProgress,
            pointer is { } named ? state.Layout.PinTagAt(named) : null));
        Refreshed?.Invoke(state.Hand);
    }

    private static IReadOnlyList<PaintPoint>? SelectionOutline(WorkbenchState state)
    {
        if (state.Selection.Item is not { } selected)
            return null;
        if (selected.IsWire)
            return state.Layout.Wires.FirstOrDefault(wire => wire.Wire.Id == selected.Id)?.Curve.Samples;
        if (state.Layout.Part(selected.Id) is not { } part)
            return null;

        var around = part.Bounds.Inflate(20);
        PaintPoint topLeft = new(around.X, around.Y);
        return [topLeft, new(around.Right, around.Y), new(around.Right, around.Bottom), new(around.X, around.Bottom), topLeft];
    }
}
