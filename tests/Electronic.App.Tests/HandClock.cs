namespace Electronic.App.Tests;

/// <summary>The clock of the view tests: it moves only when <see cref="Advance"/> is called.</summary>
/// <remarks>Brought over from HandClock.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class HandClock : TimeProvider
{
    private long _ticks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => _ticks;

    public void Advance(TimeSpan time) => _ticks += time.Ticks;
}
