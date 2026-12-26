using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;

namespace TestPanels;

/// <summary>Controls several panels share, so that what they throw names none of them.</summary>
internal static class Widgets
{
    public static Button Button(string name, string text, Action click)
    {
        var button = new Button { Name = name, Content = text };
        button.Click += (_, _) => click();
        return button;
    }

    public static Button Failing(string name) =>
        Button(name, "Fail", () => throw new InvalidOperationException("shared widget failed"));

    /// <summary>Throws when the pointer moves over it, or when the wheel turns there.</summary>
    public static Border Restless(string name, bool wheel)
    {
        var area = new Border { Name = name, Width = 48, Height = 24, Background = Brushes.Gray };
        if (wheel)
            area.PointerWheelChanged += (_, _) => throw new InvalidOperationException("wheel failed");
        else
            area.PointerMoved += (_, _) => throw new InvalidOperationException("move failed");
        return area;
    }

    /// <summary>Throws later, from no panel's type and with no input being handled.</summary>
    public static Button Deferred(string name) => Button(name, "Fail later", () => Dispatcher.UIThread.Post(
        () => throw new InvalidOperationException("deferred failure"), DispatcherPriority.Background));
}
