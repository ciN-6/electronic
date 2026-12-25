using Avalonia;
using Avalonia.Headless;
using Avalonia.Platform;
using Electronic.App.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace Electronic.App.Tests;

/// <summary>The real application with no window: headless, drawn by Skia so frames can be captured.</summary>
/// <remarks>Brought over from TestAppBuilder.cs in V1 (6502-builder, c25b817).</remarks>
public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = false,
                FrameBufferFormat = PixelFormat.Bgra8888,
                // The tests tick the render timer themselves.
                Fps = 1,
            });
}
