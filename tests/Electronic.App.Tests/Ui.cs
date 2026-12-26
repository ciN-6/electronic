using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Electronic.App.Workbenches;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Builds;
using Electronic.Tests;
using Electronic.Host.Logic;

namespace Electronic.App.Tests;

/// <summary>
/// The window showing a playthrough over a stepped logic, driven with the mouse and the keyboard, with no display. Points of the workbench are
/// given in thousandths of an inch.
/// </summary>
/// <remarks>Brought over from Ui.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class Ui
{
    private static readonly TimeSpan FrameTime = TimeSpan.FromMilliseconds(100);

    private readonly HandClock _clock;
    private readonly Func<ILogicChannels?> _channels;

    public Ui(Playthrough playthrough, IReadOnlyDictionary<string, string> texts)
        : this(playthrough, new MessageFormatter(AppTexts.Override(AppTexts.Read(AppTexts.File(AppContext.BaseDirectory)), texts)))
    {
    }

    public Ui(Playthrough playthrough, MessageFormatter formatter)
        : this(playthrough, formatter, new HandClock())
    {
    }

    /// <summary>The window over a logic of the test's own.</summary>
    public Ui(Playthrough playthrough, IReadOnlyDictionary<string, string> texts, ILogicChannels logic)
        : this(playthrough, new MessageFormatter(AppTexts.Override(AppTexts.Read(AppTexts.File(AppContext.BaseDirectory)), texts)),
            logic, new())
    {
    }

    private Ui(Playthrough playthrough, MessageFormatter formatter, HandClock clock)
        : this(playthrough, formatter, new SteppedLogic(playthrough, clock), clock)
    {
    }

    private Ui(Playthrough playthrough, MessageFormatter formatter, ILogicChannels logic, HandClock clock)
    {
        _clock = clock;
        _channels = () => logic;
        Formatter = formatter;
        Window = new(Formatter);
        Window.ShowScreen(new PlaythroughView(
            logic, playthrough, Formatter, _clock, Log.Add, () => MenuAsked++, _ => { }));
        Window.Show();
        Frames(3);
    }

    /// <summary>A window the test drives itself, which shows one screen after another.</summary>
    /// <param name="logic">The logic of the playthrough shown, if one is.</param>
    public Ui(MainWindow window, HandClock clock, Func<SteppedLogic?> logic, MessageFormatter formatter)
    {
        _clock = clock;
        _channels = logic;
        Formatter = formatter;
        Window = window;
        Window.Show();
        Frames(3);
    }

    /// <summary>The real logic, stepped; only when the test gave none of its own.</summary>
    public SteppedLogic Logic => (SteppedLogic)_channels()!;

    public MessageFormatter Formatter { get; }

    public MainWindow Window { get; }

    public PlaythroughView View => Shown!;

    private PlaythroughView? Shown => Window.GetVisualDescendants().OfType<PlaythroughView>().SingleOrDefault();

    public List<string> Log { get; } = [];

    /// <summary>How many times the player asked for the main menu.</summary>
    public int MenuAsked { get; private set; }

    public BuildState Build => Logic.Seen!.Build;

    public WorkbenchState State => Find<WorkbenchView>("Workbench").State;

    public PlacementPreview? Preview => Find<PreviewLayer>("PreviewParts").Preview;

    public Effects Effects => Find<EffectsLayer>("Effects").Shown;

    public T Find<T>(string name)
        where T : Control =>
        Window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    /// <summary>One frame: the logic runs, then what changed is laid out and rendered.</summary>
    public void Frame()
    {
        _clock.Advance(FrameTime);
        (_channels() as SteppedLogic)?.Step();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Window.RequestAnimationFrame(_ => { });
        Dispatcher.UIThread.RunJobs();
    }

    public void Frames(int count)
    {
        for (var i = 0; i < count; i++)
            Frame();
    }

    /// <summary>The frames that take a command to the logic and its answer back to the screen.</summary>
    public void Settle() => Frames(4);

    /// <summary>Runs <paramref name="seconds"/> of simulated time.</summary>
    public void Wait(double seconds) => Frames((int)Math.Ceiling(seconds / FrameTime.TotalSeconds));

    /// <summary>Where a point of the workbench is in the window.</summary>
    public Point OnScreen(PaintPoint point) =>
        Find<Panel>("Layers").TranslatePoint(
            new Point(point.X * Camera.PixelsPerMil, point.Y * Camera.PixelsPerMil), Window)!.Value;

    /// <summary>The line of the Parts list of a part, at its first grade unless told.</summary>
    public Point Line(string partId, string? grade = null)
    {
        var line = Find<ItemsControl>("PartsList").GetVisualDescendants().OfType<Border>()
            .Single(border => border.DataContext is PartLine each && each.Choice.Part.Id == partId
                && (grade is null || each.Choice.Grade == grade) && border.Classes.Contains("list-row"));
        return line.TranslatePoint(new Point(line.Bounds.Width / 2, line.Bounds.Height / 2), Window)!.Value;
    }

    /// <summary>
    /// Hands the window input with its frame loop stopped: the headless input helpers tick the render timer many times for
    /// each event. One frame follows.
    /// </summary>
    public void Input(Action<MainWindow> input)
    {
        var view = Shown;
        view?.FrameLoop.Stop();
        input(Window);
        Dispatcher.UIThread.RunJobs();
        if (view is not null && view == Shown)
            view.FrameLoop.Start();
        Frame();
    }

    public void Move(Point to, RawInputModifiers modifiers = RawInputModifiers.None) =>
        Input(window => window.MouseMove(to, modifiers));

    public void Down(Point at, MouseButton button = MouseButton.Left, RawInputModifiers modifiers = RawInputModifiers.None) =>
        Input(window => window.MouseDown(at, button, modifiers));

    public void Up(Point at, MouseButton button = MouseButton.Left, RawInputModifiers modifiers = RawInputModifiers.None) =>
        Input(window => window.MouseUp(at, button, modifiers));

    public void Click(Point at, MouseButton button = MouseButton.Left, RawInputModifiers modifiers = RawInputModifiers.None) =>
        Input(window =>
        {
            window.MouseMove(at, modifiers);
            window.MouseDown(at, button, modifiers);
            window.MouseUp(at, button, modifiers);
        });

    /// <summary>Presses on <paramref name="from"/> and moves in steps to <paramref name="to"/>, the button still down.</summary>
    public void DragTo(Point from, Point to, MouseButton button = MouseButton.Left, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        var held = button == MouseButton.Middle ? RawInputModifiers.MiddleMouseButton : RawInputModifiers.LeftMouseButton;
        Input(window =>
        {
            window.MouseMove(from, modifiers);
            window.MouseDown(from, button, modifiers);
            for (var step = 1; step <= 5; step++)
                window.MouseMove(from + (to - from) * (step / 5.0), held | modifiers);
        });
    }

    public void Drag(Point from, Point to, MouseButton button = MouseButton.Left, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        DragTo(from, to, button, modifiers);
        Up(to, button, modifiers);
    }

    public void Key(PhysicalKey key) => Input(window =>
    {
        window.KeyPressQwerty(key, RawInputModifiers.None);
        window.KeyReleaseQwerty(key, RawInputModifiers.None);
    });

    /// <summary>Clicks in the middle of a control, by its name.</summary>
    public void Press(string name)
    {
        var control = Find<Control>(name);
        control.BringIntoView();
        Frame();
        Click(control.TranslatePoint(new(control.Bounds.Width / 2, control.Bounds.Height / 2), Window)!.Value);
    }

    // Gestures of a player, on the workbench.

    public void Take(string partId) => Click(Line(partId));

    public void Click(PaintPoint at, MouseButton button = MouseButton.Left, RawInputModifiers modifiers = RawInputModifiers.None) =>
        Click(OnScreen(at), button, modifiers);

    public void Drag(PaintPoint from, PaintPoint to, RawInputModifiers modifiers = RawInputModifiers.None) =>
        Drag(OnScreen(from), OnScreen(to), MouseButton.Left, modifiers);

    public void DragTo(PaintPoint from, PaintPoint to) => DragTo(OnScreen(from), OnScreen(to));

    public void Up(PaintPoint at) => Up(OnScreen(at));

    public void Move(PaintPoint to) => Move(OnScreen(to));
}
