using System.Text.Json;

namespace Electronic.Contract.Tests;

public sealed class SavedStateDataTests
{
    [Fact]
    public void A_state_is_made_for_the_playthrough_it_is_given()
    {
        var context = new Context();
        IPlaythroughContext? given = null;
        var state = new State();
        var data = new SavedStateData(playthrough =>
        {
            given = playthrough;
            return state;
        });

        Assert.Same(state, data.Create(context));
        Assert.Same(context, given);
    }

    [Fact]
    public void A_mod_may_keep_nothing_in_a_playthrough()
    {
        Assert.Null(new SavedStateData(_ => null).Create(new Context()));
    }

    [Fact]
    public void The_point_of_the_saved_states_is_the_host_s()
    {
        Assert.Equal("saved-states", HostPoints.SavedStates.Id);
    }

    private sealed class State : ISavedState
    {
        public void Read(SavedData data)
        {
        }

        public JsonElement Write() => default;
    }

    private sealed class Context : IPlaythroughContext
    {
        public IGameMode Mode => null!;

        public BuildSummary Build => BuildSummary.Empty;

        public IReadOnlyList<ModItem<T>> Items<T>(ExtensionPoint<T> point) => [];

        public void Handle<TCommand>(Func<TCommand, Message?> handler)
            where TCommand : class
        {
        }

        public void Publish<TState>(TState? state)
            where TState : class
        {
        }

        public IRunWatch Watch(IRunObserver observer, IReadOnlyList<int> partIds) => null!;

        public void Announce(Message message)
        {
        }

        public void AskToSave()
        {
        }
    }
}
