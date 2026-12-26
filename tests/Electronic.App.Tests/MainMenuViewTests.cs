using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Electronic.Host.Saves;

namespace Electronic.App.Tests;

/// <summary>The main menu over mods and playthroughs written for one test, walked with the mouse and the keys.</summary>
/// <remarks>Brought over from MainMenuViewTests.cs and MainMenuPagesTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class MainMenuViewTests : IDisposable
{
    private readonly MenuFolders _folders = new();

    public void Dispose() => _folders.Dispose();

    private Menu Open() => new(_folders);

    [AvaloniaFact]
    public void The_menu_offers_a_new_playthrough_the_saved_games_the_mods_and_to_quit()
    {
        var menu = Open();

        Assert.Equal(["new-game", "saved-games", "mods", "quit"], menu.Rows);
        Assert.Equal("new-game", menu.Selected);
    }

    [AvaloniaFact]
    public void The_arrows_and_Enter_walk_the_pages_and_Escape_goes_back_to_where_it_was()
    {
        var menu = Open();

        menu.Key(PhysicalKey.ArrowDown);
        menu.Key(PhysicalKey.ArrowDown);
        menu.Key(PhysicalKey.Enter);
        Assert.Equal("Mods", menu.Heading);

        menu.Key(PhysicalKey.Escape);
        Assert.Equal("mods", menu.Selected);

        menu.Key(PhysicalKey.ArrowUp);
        menu.Key(PhysicalKey.Enter);
        Assert.Equal("Saved games", menu.Heading);
        menu.Click("back");
        Assert.Equal("saved-games", menu.Selected);
    }

    [AvaloniaFact]
    public void The_arrows_stop_at_the_ends()
    {
        var menu = Open();

        menu.Key(PhysicalKey.ArrowUp);
        Assert.Equal("new-game", menu.Selected);
        for (var i = 0; i < 6; i++)
            menu.Key(PhysicalKey.ArrowDown);
        Assert.Equal("quit", menu.Selected);
    }

    [AvaloniaFact]
    public void The_pointer_selects_the_row_under_it_and_Quit_quits()
    {
        var menu = Open();

        menu.Hover("quit");
        Assert.Equal("quit", menu.Selected);
        menu.Click("quit");

        Assert.Equal(1, menu.Quits);
    }

    [AvaloniaFact]
    public void A_new_playthrough_proposes_the_first_free_name_and_Enter_starts_it()
    {
        _folders.Save("Game 1");
        _folders.Save("Game 3");
        var menu = Open();

        menu.Click("new-game");
        Assert.Equal("Game 2", menu.Find<TextBox>("name").Text);
        menu.Key(PhysicalKey.Enter);

        Assert.Equal("Game 2", menu.Started!.Value.Name);
    }

    [AvaloniaFact]
    public void The_name_can_be_typed_over()
    {
        var menu = Open();
        menu.Click("new-game");

        menu.Type("Counter");
        menu.Click("start");

        Assert.Equal("Counter", menu.Started!.Value.Name);
    }

    [AvaloniaFact]
    public void A_blank_name_gives_the_proposed_one()
    {
        var menu = Open();
        menu.Click("new-game");

        menu.Type("  ");
        menu.Key(PhysicalKey.Enter);

        Assert.Equal("Game 1", menu.Started!.Value.Name);
    }

    [AvaloniaFact]
    public void Only_the_shipped_mods_that_load_start_ticked()
    {
        _folders.Shipped("base", "Base");
        _folders.Shipped("broken", "Broken", more: """, "dependencies": { "gone": "1.0.0" }""");
        _folders.Player("extra", "Extra");
        var menu = Open();

        menu.Click("new-game");
        menu.Click("start");

        Assert.Equal(["base"], menu.Started!.Value.Mods.Order());
        Assert.Null(menu.Started.Value.Mode);
    }

    [AvaloniaFact]
    public void Ticking_ticks_the_dependencies_and_unticking_the_dependents()
    {
        _folders.Player("base", "Base");
        _folders.Player("extra", "Extra", more: """, "dependencies": { "base": "1.0.0" }""");
        var menu = Open();
        menu.Click("new-game");

        menu.Click("mod-extra");
        Assert.True(menu.Ticked("mod-base"));
        Assert.True(menu.Ticked("mod-extra"));

        menu.Click("mod-base");
        Assert.False(menu.Ticked("mod-base"));
        Assert.False(menu.Ticked("mod-extra"));

        menu.Click("start");
        Assert.Empty(menu.Started!.Value.Mods);
    }

    [AvaloniaFact]
    public void A_mod_that_cannot_load_cannot_be_ticked_and_says_why()
    {
        _folders.Player("broken", "Broken", more: """, "dependencies": { "gone": "1.0.0" }""");
        var menu = Open();
        menu.Click("new-game");

        Assert.False(menu.Find<Button>("mod-broken").IsEnabled);
        Assert.Contains("Not installed: gone", menu.TextOf("mod-broken"));
        menu.Click("mod-broken");
        menu.Click("start");

        Assert.Empty(menu.Started!.Value.Mods);
    }

    [AvaloniaFact]
    public void A_game_mode_is_chosen_only_when_the_ticked_mods_bring_several()
    {
        _folders.Shipped("base", "Base", modes: [("sandbox", "Sandbox")]);
        _folders.Player("trial", "Trial", modes: [("career", "Career")]);
        var menu = Open();
        menu.Click("new-game");
        Assert.DoesNotContain("mode-sandbox", menu.Rows);

        menu.Click("start");
        Assert.Equal("sandbox", menu.Started!.Value.Mode);

        menu.Click("mod-trial");
        Assert.Contains("mode-sandbox", menu.Rows);
        Assert.True(menu.Ticked("mode-sandbox"));
        menu.Click("mode-career");
        menu.Click("start");
        Assert.Equal("career", menu.Started!.Value.Mode);

        // The chosen mode goes with its mod.
        menu.Click("mod-trial");
        menu.Click("start");
        Assert.Equal("sandbox", menu.Started!.Value.Mode);
    }

    [AvaloniaFact]
    public void With_no_mod_installed_the_pages_say_so_and_a_playthrough_can_still_start()
    {
        var menu = Open();

        menu.Click("mods");
        Assert.Contains("No mod is installed", menu.Said);
        menu.Click("back");
        menu.Click("new-game");
        Assert.Contains("No mod is installed", menu.Said);
        menu.Click("start");

        Assert.Empty(menu.Started!.Value.Mods);
        Assert.Null(menu.Started.Value.Mode);
    }

    [AvaloniaFact]
    public void Without_a_saved_playthrough_the_page_says_so()
    {
        var menu = Open();

        menu.Click("saved-games");

        Assert.Contains("No saved game yet", menu.Said);
        Assert.Equal("back", menu.Selected);
    }

    [AvaloniaFact]
    public void A_saved_playthrough_shows_its_name_and_local_date_and_opens_with_Enter()
    {
        var id = _folders.Save("NOP counter");
        var menu = Open();

        menu.Click("saved-games");
        var text = menu.TextOf("save-" + id);
        Assert.Contains("NOP counter", text);
        Assert.Contains(MenuFolders.Now.ToLocalTime().ToString("d MMM yyyy, HH:mm", System.Globalization.CultureInfo.InvariantCulture), text);
        menu.Key(PhysicalKey.Enter);

        Assert.Equal([id], menu.Opened);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_mode_is_named_only_when_the_installed_mods_bring_several(bool several)
    {
        _folders.Shipped("base", "Base", modes: [("sandbox", "Sandbox")]);
        if (several)
            _folders.Player("trial", "Trial", modes: [("career", "Career")]);
        var id = _folders.Save("One", new("sandbox", "base"));
        var menu = Open();

        menu.Click("saved-games");

        Assert.Equal(several, menu.TextOf("save-" + id).Contains("Sandbox"));
    }

    [AvaloniaFact]
    public void A_playthrough_with_no_mode_says_so_when_the_installed_mods_bring_several()
    {
        _folders.Shipped("base", "Base", modes: [("sandbox", "Sandbox")]);
        _folders.Player("trial", "Trial", modes: [("career", "Career")]);
        var id = _folders.Save("One");
        var menu = Open();

        menu.Click("saved-games");

        Assert.Contains("No game mode", menu.TextOf("save-" + id));
    }

    [AvaloniaFact]
    public void A_playthrough_that_cannot_open_is_shown_disabled_with_its_reason()
    {
        _folders.Write("data/saves/playthrough-1.json", "not a save");
        var menu = Open();

        menu.Click("saved-games");

        Assert.False(menu.Find<Button>("save-playthrough-1").IsEnabled);
        Assert.Contains("cannot be read", menu.TextOf("save-playthrough-1"));
        menu.Click("save-playthrough-1");
        Assert.Empty(menu.Opened);
    }

    [AvaloniaFact]
    public void A_playthrough_is_renamed_in_place_with_Enter_and_Escape_leaves_it_as_it_was()
    {
        var id = _folders.Save("Old");
        var menu = Open();
        menu.Click("saved-games");

        menu.Key(PhysicalKey.ArrowRight);
        Assert.Equal("rename-" + id, menu.Selected);
        menu.Key(PhysicalKey.Enter);
        menu.Type("Dropped");
        menu.Key(PhysicalKey.Escape);
        Assert.Equal("Saved games", menu.Heading);
        Assert.Contains("Old", menu.TextOf("save-" + id));

        menu.Click("rename-" + id);
        menu.Type("New");
        menu.Key(PhysicalKey.Enter);

        Assert.Contains("New", menu.TextOf("save-" + id));
        Assert.Equal("New", Assert.Single(_folders.Saves.List()).Name);
        Assert.Empty(menu.Opened);
    }

    [AvaloniaFact]
    public void A_rename_that_is_refused_says_why()
    {
        var id = _folders.Save("Old");
        using var held = _folders.Hold(id);
        var menu = Open();
        menu.Click("saved-games");

        menu.Click("rename-" + id);
        menu.Type("New");
        menu.Key(PhysicalKey.Enter);

        Assert.Contains("already open", menu.Said);
        Assert.Contains("Old", menu.TextOf("save-" + id));
    }

    [AvaloniaFact]
    public void The_mods_are_listed_with_their_version_and_the_reason_of_a_refused_one()
    {
        _folders.Shipped("base", "Base");
        _folders.Player("broken", "Broken", more: """, "dependencies": { "gone": "1.0.0" }""");
        var menu = Open();

        menu.Click("mods");

        Assert.Contains("Base", menu.TextOf("mod-base"));
        Assert.Contains("1.0.0", menu.TextOf("mod-base"));
        Assert.Contains("Not installed: gone", menu.TextOf("mod-broken"));
        Assert.DoesNotContain("Not installed", menu.TextOf("mod-base"));
    }

    [Fact]
    public void Saves_are_kept_in_the_data_folder()
    {
        Assert.Equal(Path.Combine(Path.GetFullPath("data"), "saves"), new AppFolders("program", "data").Saves);
    }
}
