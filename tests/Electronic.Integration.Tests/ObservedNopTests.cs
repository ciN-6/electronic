using Electronic.Contract;
using Electronic.Contract.Chips;

namespace Electronic.Integration.Tests;

/// <summary>An observer changes nothing in a run (ADR-0030), tried on the real <c>core</c>.</summary>
public sealed class ObservedNopTests
{
    [Fact]
    public void The_processor_runs_the_same_bus_cycles_with_and_without_an_observer_on_the_LEDs()
    {
        var (alone, none) = Run(watches: false);
        var (watched, observer) = Run(watches: true);

        Assert.Equal(0, none.Observed);
        Assert.True(observer.Observed > 100 && observer.Lit > 0);
        Assert.True(alone.Count > 1000);
        Assert.Equal(alone, watched);
    }

    private static (List<BusCycle> Cycles, LedWatch Observer) Run(bool watches)
    {
        var mode = new LedWatch(watches);
        BusRecorder recorder = null!;
        var run = NopRun.Ruled(mode, NopBuild.ClockModule, part => recorder = new(part));
        // 500 Hz.
        run.Set("clock", 0, 8);
        run.Switch(on: true);
        run.Advance(TimeSpan.FromSeconds(2));
        return (recorder.Cycles, mode);
    }

    /// <summary>The pins of the processor as one of its wakes left them to be read.</summary>
    private sealed record BusCycle(long Time, int Address, int Data, int Controls);

    /// <summary>The processor of <c>core</c>, with what its chip reads of its buses at each wake written down.</summary>
    private sealed class BusRecorder(IPart processor) : IPart, IChip, IPinDeclarations
    {
        private readonly List<PinGroup> _groups = [];
        private IChip _chip = null!;
        private IPinDeclarations _declarations = null!;

        public List<BusCycle> Cycles { get; } = [];

        public IChip CreateChip()
        {
            _chip = processor.CreateChip()!;
            return this;
        }

        public void Draw(IPainter painter)
        {
        }

        // Its first groups are the address bus, the data bus and the control outputs.
        public void Declare(IPinDeclarations pins)
        {
            _declarations = pins;
            _chip.Declare(this);
        }

        public PinGroup Group(ReadOnlySpan<int> pins, WakeOn wake, int delay)
        {
            var group = _declarations.Group(pins, wake, delay);
            _groups.Add(group);
            return group;
        }

        public void PowerOn(in Pins pins) => _chip.PowerOn(pins);

        public void Wake(in Pins pins)
        {
            Cycles.Add(new(pins.Now, pins.Read(_groups[0]), pins.Read(_groups[1]), pins.Read(_groups[2])));
            _chip.Wake(pins);
        }
    }
}
