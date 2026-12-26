using Electronic.Contract;
using Electronic.Host.Logic;
using Electronic.Host.Saves;

namespace Electronic.Host.Tests;

/// <summary>When the logic saves, and what a disk that refuses leaves.</summary>
public sealed class AutosaveTests : IDisposable
{
    private readonly PlaythroughFolder _folder = new();
    private readonly List<PlaythroughSave> _written = [];
    private readonly LogicDriver _logic;
    private readonly PlaythroughOpened _opened;
    private Message? _disk;

    public AutosaveTests()
    {
        _folder.Base();
        _opened = Assert.IsType<PlaythroughOpened>(_folder.Opener.Open(_folder.Create("base")));
        _logic = new(_opened.Playthrough, save =>
        {
            if (_disk is null)
                _written.Add(save);
            return _disk;
        });
    }

    public void Dispose()
    {
        _opened.File.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public void It_saves_every_two_minutes_and_never_waits_longer()
    {
        Assert.InRange(_logic.RunSlice(), TimeSpan.Zero, LogicLoop.SaveEvery);
        _logic.Wait(TimeSpan.FromSeconds(119));
        Assert.Empty(_written);
        Assert.InRange(_logic.RunSlice(), TimeSpan.Zero, TimeSpan.FromSeconds(1));

        _logic.Wait(TimeSpan.FromSeconds(1));
        Assert.Single(_written);
        _logic.Wait(TimeSpan.FromSeconds(120));

        Assert.Equal(2, _written.Count);
    }

    [Fact]
    public void A_save_the_disk_refuses_is_said_and_tried_again()
    {
        _disk = new("test.full");
        _logic.Wait(LogicLoop.SaveEvery);
        var refused = Assert.Single(_logic.Events().OfType<SaveRefused>());
        Assert.Equal((_disk, (long?)null), (refused.Reason, refused.Number));

        _disk = null;
        _logic.Wait(LogicLoop.SaveEvery);

        Assert.Single(_written);
        Assert.Empty(_logic.Events());
    }

    [Fact]
    public void Leaving_cuts_the_power_and_saves_and_nothing_happens_after()
    {
        _logic.Switch(on: true);
        var number = _logic.Send(n => new Leave(n));
        _logic.Send(n => TestParts.Place(n, "board"));
        _logic.Wait(LogicLoop.SaveEvery);

        Assert.Equal(number, Assert.Single(_logic.Events().OfType<PlaythroughLeft>()).Number);
        Assert.Null(_logic.Slice().Run);
        Assert.Empty(Assert.Single(_written).Workbenches[0].Parts);
    }

    [Fact]
    public void Leaving_without_saving_writes_nothing()
    {
        _logic.Send(n => new Leave(n, Save: false));
        _logic.Wait(LogicLoop.SaveEvery);

        Assert.Single(_logic.Events().OfType<PlaythroughLeft>());
        Assert.Empty(_written);
    }

    [Fact]
    public void Leaving_that_the_disk_refuses_keeps_the_playthrough_usable()
    {
        _disk = new("test.full");
        var number = _logic.Send(n => new Leave(n));
        _logic.Send(n => TestParts.Place(n, "board"));
        _logic.RunSlice();

        var events = _logic.Events();
        Assert.Equal(number, Assert.Single(events.OfType<SaveRefused>()).Number);
        Assert.Single(events.OfType<CommandDone>());
        _disk = null;
        _logic.Send(n => new Leave(n));
        _logic.RunSlice();
        Assert.Single(_logic.Events().OfType<PlaythroughLeft>());
        Assert.Single(Assert.Single(_written).Workbenches[0].Parts);
    }
}
