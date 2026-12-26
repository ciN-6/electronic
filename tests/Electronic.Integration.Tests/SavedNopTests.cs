using Electronic.App;
using Electronic.Contract.Panels;
using Electronic.Host;
using Electronic.Host.Logic;
using Electronic.Host.Saves;
using Electronic.Tests;

namespace Electronic.Integration.Tests;

/// <summary>The <see cref="NopBuild"/> saved to the disk and opened again, with the mods the program ships.</summary>
public sealed class SavedNopTests : IDisposable
{
    private const int Frequency = 0, TenHertz = 3;

    private readonly TemporaryFolder _player = new("integration-");

    public void Dispose() => _player.Dispose();

    [Fact]
    public void Opened_again_and_switched_on_it_counts()
    {
        var saves = new SaveFolder(Path.Combine(_player.Path, "saves"), new HandClock());
        var opener = new PlaythroughOpener(
            new(Path.Combine(ProgramOutput.Folder, "mods"), Path.Combine(_player.Path, "mods"))
            {
                Program = new AppRegistration(),
                PanelsContract = typeof(IPanel).Assembly,
            },
            saves);
        Assert.Null(opener.Create("NOP", ["core", "sandbox"], "sandbox", out var id));
        using (var made = Assert.IsType<PlaythroughOpened>(opener.Open(id!)).File)
        {
            var opened = new NopRun(Playthrough.Start(opener.Loaded!, made.Save).Playthrough!, NopBuild.ClockModule, save: made.Write);
            opened.Place(NopBuild.ClockModule);
            opened.Set("clock", Frequency, TenHertz);
            opened.Do(new Leave(1));
            Assert.Single(opened.Events().OfType<PlaythroughLeft>());
        }

        var again = Assert.IsType<PlaythroughOpened>(opener.Open(id!));
        using var file = again.File;
        var run = new NopRun(again.Playthrough, NopBuild.ClockModule, save: file.Write);
        Assert.Null(run.Look().Run);
        run.Switch(on: true);

        var shown = new List<int>();
        for (var look = 0; look < 150; look++)
        {
            run.Advance(TimeSpan.FromMilliseconds(20));
            var count = run.Count();
            if (shown.Count == 0 || shown[^1] != count)
                shown.Add(count);
        }

        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, 0], shown.SkipWhile(count => count != 0).Take(9));
        Assert.DoesNotContain(run.Events(), each => each is not CommandDone);
    }
}
