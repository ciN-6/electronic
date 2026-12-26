using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Electronic.App;

/// <summary>The shell of the program: it shows one screen, and can lay a message over it.</summary>
internal sealed partial class MainWindow : Window
{
    /// <summary>How long a refusal stays on screen.</summary>
    public static readonly TimeSpan RefusalTime = TimeSpan.FromSeconds(3);

    /// <summary>How long what happened to a running build stays on screen.</summary>
    public static readonly TimeSpan NoticeTime = TimeSpan.FromSeconds(6);

    /// <summary>How long what a mod announces stays over the workbench.</summary>
    public static readonly TimeSpan AnnouncementTime = TimeSpan.FromSeconds(8);

    private IScreen? _screen;

    public MainWindow(MessageFormatter formatter)
    {
        InitializeComponent();
        Title = formatter.Format(new("app.title"));
        // Before the screen and whatever holds the focus in it: under a message, none of them sees a key.
        AddHandler(KeyDownEvent, OnMessageKey, RoutingStrategies.Tunnel);
        Modal.Closed += () => ScreenHost.IsHitTestVisible = true;
        Closed += (_, _) => ScreenHost.Child = null;
    }

    public void ShowScreen<T>(T screen)
        where T : Control, IScreen
    {
        _screen = screen;
        ScreenHost.Child = screen;
    }

    /// <summary>Lays a message over the screen, in place of one already there, until a choice is made.</summary>
    /// <param name="safe">What Escape chooses.</param>
    public void Ask(string text, MessageChoice safe, MessageChoice? other = null)
    {
        ScreenHost.IsHitTestVisible = false;
        Modal.Show(text, safe, other);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        e.Handled |= _screen?.Press(e.Key) ?? false;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        _screen?.Release(e.Key);
    }

    private void OnMessageKey(object? sender, KeyEventArgs e)
    {
        if (!Modal.IsVisible)
            return;

        Modal.Press(e.Key);
        e.Handled = true;
    }
}
