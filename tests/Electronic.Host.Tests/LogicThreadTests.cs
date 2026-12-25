using Electronic.Host.Logic;

namespace Electronic.Host.Tests;

public sealed class LogicThreadTests
{
    // Joining the thread is all that waits: nothing is read from it before.
    [Fact]
    public void A_logic_thread_stops_when_disposed_twice_over()
    {
        var thread = new LogicThread(new(TestParts.All, new DefaultMode()));
        thread.Send(TestParts.Place(1, "board"));

        thread.Dispose();
        thread.Dispose();
    }
}
