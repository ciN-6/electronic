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
    private Bench? _bench;
    private Placer? _placer;
    private GestureDispatcher? _gestures;
    private bool _spaceHeld;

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
            if (_bench is { } bench && _gestures is { IsActive: false })
                bench.Hand.At = null;
            Refresh();
        };
        Viewport.PointerWheelChanged += OnPointerWheelChanged;
    }

    /// <summary>After what is shown was drawn anew, with the hand as it now is.</summary>
    public event Action<Hand>? Refreshed;

    public Bench Bench => _bench ?? throw new InvalidOperationException("The workbench has no bench yet.");

    public void Attach(Bench bench, MessageFormatter formatter, Action<string> log)
    {
        _bench = bench;
        _placer = new(bench);
        _gestures = GestureDispatcher.For(bench, _placer);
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
        if (_bench?.Show(build) == true)
            Refresh();
    }

    public void Press(PointerEventArgs e, PartLine? line = null)
    {
        _gestures?.Press(Input(e, Changed(e), line));
        Refresh();
    }

    public void Move(PointerEventArgs e, PartLine? line = null)
    {
        if (_bench is not { } bench || _gestures is null)
            return;

        var buttons = e.GetCurrentPoint(Viewport).Properties;
        var key = buttons.IsRightButtonPressed ? PointerKey.Right
            : buttons.IsMiddleButtonPressed ? PointerKey.Middle
            : PointerKey.Left;
        var input = Input(e, key, line);
        _pointerAt = input.IsOverWorkbench ? new Point(input.X, input.Y) : null;
        bench.Hand.At = input.IsOverWorkbench ? input.At : null;
        _gestures.Move(input);
        Refresh();
    }

    public void Release(PointerReleasedEventArgs e, PartLine? line = null)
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

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Pointer.Capture(Viewport);
        Press(e);
        e.Handled = true;
    }

    private void OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (_bench is not { } bench)
            return;

        var at = e.GetPosition(Viewport);
        bench.Camera.ZoomAround(e.Delta.Y, at.X, at.Y);
        bench.Hand.At = bench.Camera.ToWorkbench(at.X, at.Y);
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
            key, at.X, at.Y, Bench.Camera.ToWorkbench(at.X, at.Y), new Rect(Viewport.Bounds.Size).Contains(at),
            e.KeyModifiers.HasFlag(KeyModifiers.Shift), _spaceHeld, line?.Pick);
    }

    /// <summary>Brings every layer up to what the bench and the gestures now hold.</summary>
    private void Refresh()
    {
        if (_bench is not { } bench || _placer is null || _gestures is null)
            return;

        var camera = bench.Camera;
        Layers.RenderTransform = new MatrixTransform(new Matrix(camera.Zoom, 0, 0, camera.Zoom, camera.PanX, camera.PanY));
        Build.Show(bench.Layout, camera.Zoom);
        PreviewParts.Show(_gestures.Preview ?? _placer.Preview(), camera.Zoom);

        PaintPoint? pointer = _pointerAt is { } p ? camera.ToWorkbench(p.X, p.Y) : null;
        Effects.Show(new(
            camera.Zoom,
            SelectionOutline(bench),
            pointer is { } over && bench.Hand.Part is null ? bench.Layout.ConnectionAt(over)?.At : null,
            _gestures.WireInProgress,
            pointer is { } named ? bench.Layout.PinTagAt(named) : null));
        Refreshed?.Invoke(bench.Hand);
    }

    private static IReadOnlyList<PaintPoint>? SelectionOutline(Bench bench)
    {
        if (bench.Selection.Item is not { } selected)
            return null;
        if (selected.IsWire)
            return bench.Layout.Wires.FirstOrDefault(wire => wire.Wire.Id == selected.Id)?.Curve.Samples;
        if (bench.Layout.Part(selected.Id) is not { } part)
            return null;

        var around = part.Bounds.Inflate(20);
        PaintPoint topLeft = new(around.X, around.Y);
        return [topLeft, new(around.Right, around.Y), new(around.Right, around.Bottom), new(around.X, around.Bottom), topLeft];
    }
}
