using Electronic.Contract;
using Electronic.Host.Mods;

namespace Electronic.Integration.Tests;

/// <summary>
/// The Career of <c>core</c> judging whatever is placed, for the measures: it asks for no bought copy, so that a part no mod
/// brings can give the clock, and a mod beside it puts the trial tech's threshold out of reach, so that the validation
/// goes on. It counts what its judge's observer is called and allocates.
/// </summary>
internal sealed class JudgedCareer(LoadedMods mods) : IGameMode
{
    private readonly IGameMode _career = mods.Items(HostPoints.GameModes).Single(mode => mode.Id == "career").Item.Class.Create();

    public int Observed { get; private set; }

    /// <summary>How often the rules were heard: each time with a trial that had moved.</summary>
    public int Raised { get; private set; }

    /// <summary>By <see cref="IRunObserver.Raised"/>, between two slices, where acting may allocate.</summary>
    public long AllocatedWhenHeard { get; private set; }

    public AvailableParts Available => AvailableParts.NoLimit;

    /// <summary>The mods the program ships, and the one that makes the trial tech endless.</summary>
    public static LoadedMods Load()
    {
        var player = Directory.CreateTempSubdirectory("endless-");
        try
        {
            var mod = player.CreateSubdirectory("endless");
            File.WriteAllText(
                Path.Combine(mod.FullName, "mod.json"),
                """{ "id": "endless", "name": "Endless", "version": "1.0.0", "host": "0.2.0", "loadAfter": ["core"] }""");
            File.WriteAllText(
                Path.Combine(mod.CreateSubdirectory("techs").FullName, "hard-wired-nop.json"),
                """{ "successConditions": { "nop": { "threshold": 1e300 } } }""");
            var loaded = NopRun.LoadShipped(player.FullName);
            if (loaded.Refused.Count > 0 || loaded.Mods.All(each => each.Manifest.Id != "endless"))
                throw new InvalidOperationException("The mod of the measures was not loaded.");
            return loaded;
        }
        finally
        {
            player.Delete(recursive: true);
        }
    }

    public void Begin(IPlaythroughContext context) => _career.Begin(new Context(context, mods, this));

    public Message? Exchange(CopyExchange exchange) => null;

    public void BuildChanged() => _career.BuildChanged();

    public void PowerChanged(bool on) => _career.PowerChanged(on);

    private sealed class Context(IPlaythroughContext host, LoadedMods mods, JudgedCareer counts) : IPlaythroughContext
    {
        public IGameMode Mode => host.Mode;

        public BuildSummary Build => host.Build;

        public IReadOnlyList<ModItem<T>> Items<T>(ExtensionPoint<T> point) => mods.Items(point);

        public void Handle<TCommand>(Func<TCommand, Message?> handler)
            where TCommand : class => host.Handle(handler);

        public void Publish<TState>(TState? state)
            where TState : class => host.Publish(state);

        public IRunWatch Watch(IRunObserver observer, IReadOnlyList<int> partIds) =>
            host.Watch(new Counted(observer, counts), partIds);

        public void Announce(Message message) => host.Announce(message);

        public void AskToSave() => host.AskToSave();
    }

    private sealed class Counted(IRunObserver judge, JudgedCareer counts) : IRunObserver
    {
        public void Begin(in ObservedParts parts) => judge.Begin(parts);

        public void Observe(in ObservedParts parts)
        {
            counts.Observed++;
            judge.Observe(parts);
        }

        public void Raised()
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            judge.Raised();
            counts.AllocatedWhenHeard += GC.GetAllocatedBytesForCurrentThread() - before;
            counts.Raised++;
        }
    }
}
