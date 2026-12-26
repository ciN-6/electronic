using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Saves;

namespace Electronic.Host.Logic;

/// <summary>When a playthrough is saved, and by what. Used on the logic thread alone.</summary>
internal sealed class Saving(SaveCapture capture, Func<PlaythroughSave, Message?> write, TimeProvider time)
{
    private long _last = time.GetTimestamp();

    public bool Due => capture.Hub.Asked || time.GetElapsedTime(_last) >= LogicLoop.SaveEvery;

    /// <summary>Before a save is due of itself.</summary>
    public TimeSpan Until
    {
        get
        {
            var left = LogicLoop.SaveEvery - time.GetElapsedTime(_last);
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    /// <returns>Null when written, else why not: the next one tries again.</returns>
    public Message? Save(BuildState build, int nextId, ulong? seed, DesktopLayout? layout)
    {
        var save = capture.Capture(build, nextId, seed, layout);
        // After the states wrote, so that one asking while it does is not saved at every slice.
        capture.Hub.Asked = false;
        _last = time.GetTimestamp();
        return write(save);
    }
}
