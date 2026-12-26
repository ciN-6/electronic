using Electronic.Contract;

namespace Core.Tests;

/// <summary>Watched LEDs as a test sets them: bit i of <see cref="Lit"/> is the i-th LED, at a time set by hand.</summary>
internal sealed class FakeObserved(int count = 3) : IObservedAccess
{
    public long Now { get; set; }

    public int Count => count;

    public int Lit { get; set; }

    public bool Raised { get; set; }

    public ObservedParts Parts => new(this);

    public bool IsHigh(int part, int pin) => throw new NotSupportedException();

    public double Volts(int part, int pin) => throw new NotSupportedException();

    public double Amperes(int part, int element) => throw new NotSupportedException();

    public double Brightness(int part, int element) => throw new NotSupportedException();

    public bool IsLit(int part, int element) => (Lit & (1 << part)) != 0;

    public void Raise() => Raised = true;
}
