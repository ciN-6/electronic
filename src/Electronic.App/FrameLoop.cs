using Avalonia.Controls;

namespace Electronic.App;

/// <summary>The frame loop, on the UI thread, in step with the display: it runs one frame's work just before each render.</summary>
/// <remarks>Brought over from FrameLoop.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class FrameLoop(TopLevel window, Action frame)
{
    private Action<TimeSpan>? _callback;

    public void Start()
    {
        if (_callback is not null)
            return;
        Action<TimeSpan>? callback = null;
        callback = _ => OnFrame(callback!);
        _callback = callback;
        window.RequestAnimationFrame(callback);
    }

    /// <summary>The frame already asked for does nothing.</summary>
    public void Stop() => _callback = null;

    private void OnFrame(Action<TimeSpan> callback)
    {
        if (callback != _callback)
            return;

        frame();
        window.RequestAnimationFrame(callback);
    }
}
