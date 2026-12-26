using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Electronic.Contract;

namespace Electronic.App.Tests;

/// <summary>From the main menu to a playthrough and back, over files and mods written for one test.</summary>
public sealed class NavigatorTests : IDisposable
{
    private const string First = "playthrough-1";
    private const string Second = "playthrough-2";

    private readonly PlayerData _player = new();

    public void Dispose() => _player.Dispose();

    private Run Start(string? open = null, IReadOnlySet<string>? accepted = null) => new(_player, open, accepted);

    private bool CanOpen(string id)
    {
        var refusal = _player.Saves.Open(id, out var open);
        open?.Dispose();
        return refusal is null;
    }

    /// <summary>Makes the disk refuse the next writes of a playthrough: a folder stands where its file is written.</summary>
    private void BreakDisk(string id) => Directory.CreateDirectory(Path.Combine(_player.Folders.Saves, id + ".new"));

    private static bool PowerOn(Run run) => run.Ui.Find<ToggleButton>("PowerSwitch").IsChecked == true;

    [AvaloniaFact]
    public void The_program_starts_on_the_menu_and_Quit_closes_it()
    {
        using var run = Start();

        Assert.True(run.InMenu);
        Assert.Null(run.Message);
        run.Press("quit");

        Assert.True(run.Closed);
    }

    [AvaloniaFact]
    public void A_new_playthrough_wired_then_left_opens_again_as_it_was_with_the_power_off()
    {
        using var run = Start();
        run.NewPlaythrough("My first LED");
        Assert.True(run.Playing);
        SmallBuild.Wire(run);
        run.Press("PowerSwitch");
        Assert.True(PowerOn(run));
        var built = SmallBuild.Describe(run.Ui.Build);
        Assert.Equal(7, built.Count);

        run.Leave();
        Assert.True(run.Logics[0].Disposed);
        Assert.True(CanOpen(First));
        run.OpenSaved(First);

        Assert.Equal(built, SmallBuild.Describe(run.Ui.Build));
        Assert.False(PowerOn(run));
        Assert.Null(run.Message);
        Assert.Empty(run.Restarts);
    }

    [AvaloniaFact]
    public void Closing_the_window_saves_and_another_start_opens_the_same_build()
    {
        using var run = Start();
        run.NewPlaythrough();
        SmallBuild.Wire(run);
        var built = SmallBuild.Describe(run.Ui.Build);

        // The second request finds the playthrough already leaving.
        run.Window.Close();
        run.Close();

        Assert.True(run.Closed);
        Assert.Single(run.Logics[0].Sent.OfType<Electronic.Host.Logic.Leave>());
        Assert.True(run.Logics[0].Disposed);
        using var again = Start();
        again.OpenSaved(First);
        Assert.Equal(built, SmallBuild.Describe(again.Ui.Build));
        Assert.False(PowerOn(again));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Closing_while_minimised_saves_and_closes_or_shows_the_question(bool refused)
    {
        using var run = Start();
        run.NewPlaythrough();
        if (refused)
            BreakDisk(First);
        run.Window.WindowState = WindowState.Minimized;

        run.Close();

        Assert.Equal(!refused, run.Closed);
        if (!refused)
            return;

        Assert.Equal(WindowState.Normal, run.Window.WindowState);
        Assert.Contains("could not be saved", run.Message);
    }

    [AvaloniaFact]
    public void Open_at_start_goes_straight_into_the_playthrough()
    {
        using (var run = Start())
        {
            run.NewPlaythrough();
            run.Leave();
        }

        using var again = Start(First);

        Assert.True(again.Playing);
    }

    [AvaloniaFact]
    public void A_playthrough_open_elsewhere_is_said()
    {
        using var run = Start();
        run.NewPlaythrough();
        run.Leave();
        Assert.Null(_player.Saves.Open(First, out var held));

        using (held)
            run.OpenSaved(First);

        Assert.True(run.InMenu);
        Assert.Contains("already open", run.Message);
        run.Press("SafeChoice");
        Assert.Null(run.Message);
    }

    [AvaloniaFact]
    public void The_copy_saved_before_opens_when_the_file_cannot_be_read_and_its_time_is_said()
    {
        using var run = Start();
        run.NewPlaythrough();
        run.Leave();
        File.WriteAllText(Path.Combine(_player.Folders.Saves, First + ".json"), "cut");

        // Listed, and so dated, by the copy.
        var saved = Assert.Single(_player.Saves.List()).SavedAt!.Value.ToLocalTime();
        run.OpenSaved(First);

        Assert.True(run.Playing);
        Assert.Contains("copy saved before", run.Message);
        Assert.Contains(saved.ToString(MainMenuView.DateFormat, System.Globalization.CultureInfo.InvariantCulture), run.Message);
    }

    [AvaloniaFact]
    public void A_missing_mod_is_named_and_Cancel_leaves_the_playthrough_closed()
    {
        _player.CheapParts();
        using (var run = Start())
        {
            run.NewPlaythrough("My first LED", "mod-cheap-parts");
            SmallBuild.Wire(run);
            run.Leave();
        }

        _player.Remove("cheap-parts");
        var file = _player.File(First);
        using var again = Start();
        again.OpenSaved(First);

        Assert.Contains("Cheap parts: It is not installed", again.Message);
        Assert.Equal(("Cancel", "Open anyway"), (again.Choice("SafeChoice"), again.Choice("OtherChoice")));
        CaptureTests.Capture(again.Window, "missing-mod.png");
        again.Ui.Key(PhysicalKey.Escape);

        Assert.True(again.InMenu);
        Assert.Null(again.Message);
        Assert.Empty(again.Logics);
        Assert.True(CanOpen(First));
        Assert.Equal(file, _player.File(First));
    }

    [AvaloniaFact]
    public void Opened_anyway_its_parts_are_ghosts_and_they_are_parts_again_once_the_mod_is_back()
    {
        _player.CheapParts();
        IReadOnlyList<string> built;
        using (var run = Start())
        {
            run.NewPlaythrough("My first LED", "mod-cheap-parts");
            SmallBuild.Wire(run);
            built = SmallBuild.Describe(run.Ui.Build);
            run.Leave();
        }

        _player.Remove("cheap-parts");
        using (var without = Start())
        {
            without.OpenSaved(First);
            without.Press("OtherChoice");

            var ghosts = without.Ui.Build.Parts.Where(part => part.Ghost is not null).Select(part => part.PartId);
            Assert.Equal(["breadboard", "led-red", "led-red"], ghosts);
            Assert.Contains("Cheap parts", without.Notice);
            // It stays as long as a ghost does.
            without.Advance(MainWindow.NoticeTime);
            Assert.Contains("Cheap parts", without.Notice);
            CaptureTests.Capture(without.Window, "ghost-board.png");
            without.Press("PowerSwitch");
            Assert.False(PowerOn(without));
            Assert.Contains("power stays off", without.Ui.Find<TextBlock>("RefusalText").Text);
            without.Leave();
        }

        _player.CheapParts();
        using var back = Start();
        back.OpenSaved(First);

        Assert.Null(back.Message);
        Assert.Equal("", back.Notice);
        Assert.Equal(built, SmallBuild.Describe(back.Ui.Build));
    }

    [AvaloniaFact]
    public void A_ghost_is_removed_and_then_the_power_comes_on()
    {
        _player.Display();
        using (var run = Start())
        {
            run.NewPlaythrough(null, "mod-display");
            Assert.True(run.Playing, run.Message);
            run.Ui.Take("lcd-8x1");
            run.Ui.Click(new PaintPoint(2000, 2000));
            run.Ui.Take("mini-board");
            run.Ui.Click(new PaintPoint(5000, 2000));
            run.Ui.Settle();
            run.Ui.Drag(SmallBuild.Hole(run, "a1"), SmallBuild.Hole(run, "a5"));
            run.Ui.Settle();
            run.Leave();
        }

        _player.Remove("display");
        using var without = Start();
        without.OpenSaved(First);
        without.Press("OtherChoice");

        // The names went with the mod: no key is shown for one.
        var board = without.Ui.Build.Parts.Single(part => part.PartId == "mini-board");
        without.Ui.Click(new PaintPoint(board.Position.X - 100, board.Position.Y - 100));
        without.Ui.Key(PhysicalKey.Delete);
        without.Ui.Settle();
        var refusal = without.Ui.Find<TextBlock>("RefusalText").Text!;
        Assert.Contains("mini-board", refusal);
        Assert.DoesNotContain("part.", refusal);

        without.Press("PowerSwitch");
        Assert.False(PowerOn(without));
        var wire = Assert.Single(without.Ui.State.Layout.Wires).Curve.Samples;
        without.Ui.Click(wire[wire.Count / 2]);
        without.Ui.Key(PhysicalKey.Delete);
        without.Ui.Settle();
        foreach (var part in new[] { "mini-board", "lcd-8x1" })
        {
            without.Ui.Click(without.Ui.State.Layout.Parts.Single(each => each.Part.PartId == part).Bounds.Centre);
            without.Ui.Key(PhysicalKey.Delete);
            without.Ui.Settle();
        }

        Assert.Empty(without.Ui.Build.Parts);
        Assert.Equal("", without.Notice);
        without.Press("PowerSwitch");
        Assert.True(PowerOn(without));
    }

    [AvaloniaFact]
    public void Ghost_parts_and_wires_are_shown_beside_the_live_ones()
    {
        _player.CheapParts("led-red");
        _player.Display();
        using (var run = Start())
        {
            run.NewPlaythrough("My first LED", "mod-cheap-parts", "mod-display");
            SmallBuild.Wire(run);
            var ui = run.Ui;
            ui.Take("lcd-8x1");
            ui.Click(SmallBuild.Hole(run, "f34"));
            ui.Take("ribbon");
            ui.Click(SmallBuild.Hole(run, "e11"));
            ui.Click(SmallBuild.Hole(run, "g30"));
            ui.Drag(SmallBuild.Hole(run, "a12"), SmallBuild.Hole(run, "tn12"));
            ui.Settle();
            run.Leave();
        }

        _player.Remove("cheap-parts");
        _player.Remove("display");
        using var without = Start();
        without.OpenSaved(First);
        without.Press("OtherChoice");
        without.Ui.Move(new PaintPoint(200, 200));

        Assert.Contains(without.Ui.Build.Parts, part => part.PartId == "lcd-8x1" && part.Ghost is not null);
        Assert.Contains(without.Ui.Build.Parts, part => part.PartId == "led-red" && part.Ghost is not null);
        Assert.Contains(without.Ui.Build.Parts, part => part.PartId == "resistor-220" && part.Ghost is null);
        Assert.Contains(without.Ui.Build.Wires, wire => wire.Ghost is not null);
        Assert.Contains(without.Ui.Build.Wires, wire => wire.Ghost is null);
        Assert.Contains("Display", without.Notice);
        // Closer, the whole board still in sight.
        without.Ui.Input(window => window.MouseWheel(without.Ui.OnScreen(new(0, 1500)), new(0, 2)));
        without.Ui.Settle();
        CaptureTests.Capture(without.Window, "ghost-parts.png");

        // Moved, a ghost is still drawn as one.
        var lcd = without.Ui.State.Layout.Parts.Single(part => part.Part.PartId == "lcd-8x1").Bounds.Centre;
        without.Ui.DragTo(lcd, lcd + new PaintPoint(500, 0));
        Assert.True(without.Ui.Preview!.IsGhost);
    }

    [AvaloniaFact]
    public void Without_the_mod_of_its_mode_a_playthrough_does_not_open()
    {
        _player.Strict();
        using (var run = Start())
        {
            run.NewPlaythrough(null, "mod-sandbox", "mod-rules", "mode-strict");
            run.Leave();
        }

        // On another computer: Windows does not delete an assembly this process has loaded.
        using var other = new PlayerData();
        other.TakeSave(_player, First);
        using var again = new Run(other);
        again.OpenSaved(First);

        Assert.Contains("needs the mod Rules for its game mode", again.Message);
        Assert.False(again.Ui.Find<Button>("OtherChoice").IsVisible);
        Assert.True(again.InMenu);
        Assert.Null(other.Saves.Open(First, out var open));
        open!.Dispose();
    }

    [AvaloniaFact]
    public void Other_mods_than_those_loaded_ask_for_a_restart()
    {
        _player.CheapParts();
        _player.Display();
        using (var before = Start())
        {
            before.NewPlaythrough();
            before.Leave();
            before.NewPlaythrough(null, "mod-display");
            Assert.Equal(Second, Assert.Single(before.Restarts).Id);
            Assert.True(before.Closed);
        }

        _player.Remove("display");
        using var run = Start();
        run.OpenSaved(First);
        run.Leave();
        run.OpenSaved(First);
        Assert.Empty(run.Restarts);
        run.Leave();
        run.NewPlaythrough(null, "mod-cheap-parts");

        var restart = Assert.Single(run.Restarts);
        Assert.Equal("playthrough-3", restart.Id);
        Assert.Empty(restart.Accepted);
        Assert.True(run.Closed);
        Assert.True(CanOpen(restart.Id));
    }

    [AvaloniaFact]
    public void A_restart_carries_the_mods_accepted()
    {
        _player.Display();
        using (var before = Start())
        {
            before.NewPlaythrough(null, "mod-display");
            before.Leave();
        }

        _player.Remove("display");
        _player.CheapParts();
        using var run = Start();
        run.NewPlaythrough(null, "mod-cheap-parts");
        run.Leave();
        run.OpenSaved(First);
        run.Press("OtherChoice");

        var restart = Assert.Single(run.Restarts);
        Assert.Equal((First, "display"), (restart.Id, Assert.Single(restart.Accepted)));
    }

    [AvaloniaFact]
    public void A_save_refused_while_playing_is_a_notice_and_the_playthrough_goes_on()
    {
        using var run = Start();
        run.NewPlaythrough();
        BreakDisk(First);

        run.Advance(Electronic.Host.Logic.LogicLoop.SaveEvery);

        Assert.True(run.Playing);
        Assert.Contains("could not be saved", run.Notice);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_save_refused_while_leaving_lets_stay_or_leave_without_saving(bool closing)
    {
        using var run = Start();
        run.NewPlaythrough();
        BreakDisk(First);
        var file = _player.File(First);
        void Leave()
        {
            if (closing)
                run.Close();
            else
                run.Press("MainMenu");
        }

        Leave();
        Assert.Contains("could not be saved", run.Message);
        run.Press("SafeChoice");
        Assert.True(run.Playing);
        Assert.False(run.Closed);

        Leave();
        run.Press("OtherChoice");

        Assert.Equal(closing, run.Closed);
        Assert.Equal(!closing, run.InMenu);
        Assert.True(run.Logics[0].Disposed);
        Assert.True(CanOpen(First));
        Assert.Equal(file, _player.File(First));
    }

    [AvaloniaFact]
    public void A_mode_that_fails_goes_back_to_the_menu_and_leaves_the_file_as_it_was()
    {
        _player.Strict();
        using var run = Start();
        run.NewPlaythrough(null, "mod-sandbox", "mod-rules", "mode-strict");
        var file = _player.File(First);

        run.Ui.Take("breadboard");
        run.Ui.Click(new PaintPoint(3000, 2000));
        run.Ui.Settle();

        Assert.True(run.InMenu);
        Assert.Contains("mod rules failed", run.Message);
        Assert.Contains("lost count", run.Message);
        Assert.Contains("The game is closed", run.Message);
        Assert.Contains("last save is kept", run.Message);
        Assert.True(run.Logics[0].Disposed);
        Assert.True(CanOpen(First));
        Assert.Equal(file, _player.File(First));
        Assert.Contains("lost count", _player.Log);
    }

    [AvaloniaFact]
    public void A_fault_of_the_window_closes_the_playthrough_without_saving_and_is_logged()
    {
        using var run = Start();
        run.NewPlaythrough();
        var file = _player.File(First);

        Dispatcher.UIThread.Post(() => throw new InvalidOperationException("boom"));
        run.Ui.Settle();

        Assert.True(run.InMenu);
        Assert.Contains("closed without saving", run.Message);
        Assert.True(run.Logics[0].Disposed);
        Assert.True(CanOpen(First));
        Assert.Equal(file, _player.File(First));
        Assert.Contains("boom", _player.Log);
    }

    [AvaloniaFact]
    public void The_log_holds_the_report_of_the_mods_loaded()
    {
        using var run = Start();
        run.NewPlaythrough();

        Assert.Contains("core 0.1.0 — Core (shipped)", _player.Log);
    }

    [AvaloniaFact]
    public void The_menu_runs_no_code_of_a_mod()
    {
        var marker = Path.Combine(Path.GetDirectoryName(_player.Folders.LogFile)!, "marker");
        _player.Intruder(marker);
        using var run = Start();

        run.Press("mods");
        run.Press("back");
        run.Press("new-game");
        run.Press("back");
        run.Press("saved-games");

        Assert.False(File.Exists(marker));
    }
}
