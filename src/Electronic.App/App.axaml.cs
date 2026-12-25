using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Electronic.App.Look;

namespace Electronic.App;

/// <summary>The application: its styles, and its window on a desktop.</summary>
/// <param name="window">Makes the main window; none in a test, which makes its own.</param>
internal sealed partial class App(Func<Window>? window) : Application
{
    public App()
        : this(null)
    {
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        PaletteBrushes.Add(Resources);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && window is not null)
            desktop.MainWindow = window();
        base.OnFrameworkInitializationCompleted();
    }
}
