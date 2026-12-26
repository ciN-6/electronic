using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Electronic.Contract;
using Electronic.Host.Logic;

namespace Electronic.App.Tests;

/// <summary>
/// The panels of a test mod, loaded by the real loader, in the drawers of a playthrough of the shipped mods: what they
/// show and ask, where the player puts them, and what becomes of one that throws.
/// </summary>
public sealed class PanelTests
{
    private static void View(PanelPlayer player, string id)
    {
        var menu = player.Run.Window.GetVisualDescendants().OfType<Avalonia.Controls.Menu>().Single(each => each.Name == "ViewMenu");
        var items = (IEnumerable<MenuItem>)menu.Items.Cast<MenuItem>().Single().ItemsSource!;
        items.Single(item => item.Name == $"view-{id}").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        player.Ui.Settle();
    }

    private static IReadOnlyDictionary<string, bool> Menu(PanelPlayer player)
    {
        var menu = player.Run.Window.GetVisualDescendants().OfType<Avalonia.Controls.Menu>().Single(each => each.Name == "ViewMenu");
        return ((IEnumerable<MenuItem>)menu.Items.Cast<MenuItem>().Single().ItemsSource!)
            .ToDictionary(item => item.Name!, item => item.IsChecked);
    }

    [AvaloniaFact]
    public void The_mods_panels_are_tabs_in_their_drawers_with_no_change_to_the_program()
    {
        using var player = new PanelPlayer();

        Assert.True(player.Sees("tab-tally"));
        Assert.True(player.Sees("tab-fragile"));
        Assert.True(player.Sees("tab-faulty"));
        Assert.False(player.Sees("tab-gauge"));
        Assert.Equal("Counted: 0", player.Text("tally-count"));
        // The Parts list stays while there is no limit.
        Assert.True(player.Ui.Find<Border>("PartsPanel").IsVisible);
    }

    [AvaloniaFact]
    public void Without_a_panel_there_is_no_drawer_and_no_View_menu()
    {
        using var data = new PlayerData();
        using var run = new Run(data);
        run.NewPlaythrough("Bare");
        run.Ui.Settle();

        Assert.False(run.Ui.Find<Avalonia.Controls.Menu>("ViewMenu").IsVisible);
        // The panels of the Career are not there in the Sandbox: its drawers take no room.
        Assert.DoesNotContain(
            run.Window.GetVisualDescendants().OfType<Control>(),
            control => control.Name?.StartsWith("drawer-") == true && control.IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void A_command_of_the_mod_changes_what_the_panel_shows_and_a_refusal_is_said_by_the_program()
    {
        using var player = new PanelPlayer();

        player.Press("tally-add");
        Assert.Equal("Counted: 1", player.Text("tally-count"));

        for (var i = 0; i < 5; i++)
            player.Press("tally-add");

        Assert.Equal("Counted: 5", player.Text("tally-count"));
        Assert.Equal("The tally is full at 5.", player.Text("RefusalText"));
    }

    [AvaloniaFact]
    public void The_state_of_the_mod_is_saved_and_comes_back()
    {
        using var player = new PanelPlayer();
        player.Press("tally-add");
        player.Press("tally-add");

        player.Reopen();

        Assert.Equal("Counted: 2", player.Text("tally-count"));
    }

    [AvaloniaFact]
    public void A_panel_closed_from_its_tab_and_reopened_shows_what_it_showed()
    {
        using var player = new PanelPlayer();
        player.Press("tally-note");
        player.Run.Ui.Input(window => window.KeyTextInput("led"));

        player.Press("close-tally");

        Assert.False(player.Sees("tab-tally"));
        Assert.False(player.Sees("tally-note"));
        Assert.False(Menu(player)["view-tally"]);

        View(player, "tally");

        Assert.Equal("led", player.Look<TextBox>("tally-note")!.Text);
        Assert.True(Menu(player)["view-tally"]);
    }

    [AvaloniaFact]
    public void A_panel_the_View_menu_unticks_is_closed()
    {
        using var player = new PanelPlayer();

        View(player, "tally");

        Assert.False(player.Sees("tab-tally"));
    }

    [AvaloniaFact]
    public void A_panel_hears_no_change_while_hidden_and_one_when_shown_again()
    {
        using var player = new PanelPlayer();
        // The count's tag says how many times its view heard a change.
        var count = player.Look<TextBlock>("tally-count")!;
        player.Press("close-tally");
        var heard = count.Tag;

        player.Run.Ui.Logic.Send(new ModCommand(1000, Add(player, 1)));
        player.Ui.Settle();
        player.Run.Ui.Logic.Send(new ModCommand(1001, Add(player, 1)));
        player.Ui.Settle();

        Assert.Equal(heard, count.Tag);

        View(player, "tally");

        Assert.Equal((int)heard! + 1, count.Tag);
        Assert.Equal("Counted: 2", player.Text("tally-count"));
    }

    // The mod's command, made from the assembly the loader loaded.
    private static object Add(PanelPlayer player, int count)
    {
        var sent = player.Run.Ui.Logic.Sent.OfType<ModCommand>().FirstOrDefault();
        if (sent is null)
        {
            var view = player.Look<TextBlock>("tally-count");
            var assembly = System.Runtime.Loader.AssemblyLoadContext.All
                .Where(context => context.Name == "mod:test-panels")
                .SelectMany(context => context.Assemblies)
                .Last(each => each.GetName().Name == "TestPanels");
            return Activator.CreateInstance(assembly.GetType("TestPanels.AddTally")!, count)!;
        }

        return Activator.CreateInstance(sent.Payload.GetType(), count)!;
    }

    [AvaloniaFact]
    public void A_panel_whose_state_is_gone_loses_its_tab_and_finds_its_place_again()
    {
        using var player = new PanelPlayer();
        player.Press("tally-fit");
        Assert.True(player.Sees("tab-gauge"));
        player.Ui.Drag(player.Middle("tab-gauge"), player.Middle("tab-tally"), MouseButton.Left);
        player.Ui.Settle();
        player.Press("gauge-note");
        player.Run.Ui.Input(window => window.KeyTextInput("5 V"));
        player.Press("tab-tally");

        player.Press("tally-fit");

        Assert.False(player.Sees("tab-gauge"));
        Assert.DoesNotContain("view-gauge", Menu(player).Keys);

        player.Press("tally-fit");
        player.Press("tab-gauge");

        Assert.Same(Tabs(player, "tally"), Tabs(player, "gauge"));
        Assert.Equal("5 V", player.Look<TextBox>("gauge-note")!.Text);
    }

    private static Control Tabs(PanelPlayer player, string id) =>
        (Control)player.Look<Border>($"tab-{id}")!.Parent!;

    [AvaloniaFact]
    public void A_panel_that_throws_while_made_shows_its_error_and_is_made_again()
    {
        using var player = new PanelPlayer();

        // First of its drawer, it is made as the playthrough opens.
        Assert.Equal(
            "The panel of the mod Test panels failed: InvalidOperationException: not ready", player.Text("error-fragile"));
        Assert.True(player.Run.Playing);

        player.Press("again-fragile");

        Assert.True(player.Sees("fragile-ready"));
        Assert.False(player.Sees("error-fragile"));
    }

    [AvaloniaTheory]
    [InlineData("faulty-click", "click failed")]
    [InlineData("faulty-state", "state callback failed")]
    [InlineData("faulty-layout", "layout failed")]
    public void A_panel_that_throws_shows_its_error_and_the_others_go_on(string button, string message)
    {
        using var player = new PanelPlayer();
        player.Press("tally-note");
        player.Run.Ui.Input(window => window.KeyTextInput("kept"));

        player.Press(button);
        player.Ui.Settle();

        Assert.True(player.Run.Playing);
        Assert.Null(player.Run.Message);
        Assert.EndsWith(message, player.Text("error-faulty"));
        Assert.Contains(message, player.Data.Log);
        Assert.Equal("kept", player.Look<TextBox>("tally-note")!.Text);
        player.Press("tally-add");
        Assert.DoesNotContain("Counted: 0", player.Text("tally-count"));

        player.Press("again-faulty");

        Assert.True(player.Sees("faulty-body"));
        Assert.False(player.Sees("error-faulty"));
        player.Press("faulty-click");
        Assert.EndsWith("click failed", player.Text("error-faulty"));
    }

    [AvaloniaFact]
    public void What_a_shared_class_throws_on_a_click_is_blamed_on_the_panel_clicked()
    {
        using var player = new PanelPlayer();

        player.Press("tally-fail");

        Assert.EndsWith("shared widget failed", player.Text("error-tally"));
        Assert.True(player.Sees("faulty-body"));
        Assert.True(player.Run.Playing);
    }

    [AvaloniaFact]
    public void What_a_shared_class_throws_on_the_wheel_is_blamed_on_the_panel_under_the_pointer()
    {
        using var player = new PanelPlayer();
        var at = player.Middle("faulty-wheel");

        player.Ui.Input(window => window.MouseWheel(at, new(0, -1)));
        player.Ui.Settle();

        Assert.True(player.Run.Playing);
        Assert.EndsWith("wheel failed", player.Text("error-faulty"));
    }

    [AvaloniaFact]
    public void What_a_shared_class_throws_on_a_pointer_move_is_blamed_on_the_panel_under_the_pointer()
    {
        using var player = new PanelPlayer();
        var at = player.Middle("faulty-move");

        player.Ui.Input(window => window.MouseMove(at));
        player.Ui.Settle();

        Assert.True(player.Run.Playing);
        Assert.EndsWith("move failed", player.Text("error-faulty"));
    }

    [AvaloniaFact]
    public void A_size_dragged_is_kept_when_the_pointer_is_taken_away()
    {
        using var player = new PanelPlayer();
        var grip = player.Middle("grip-left");
        Avalonia.Input.IPointer? pointer = null;
        player.Run.Window.AddHandler(
            InputElement.PointerMovedEvent, (_, e) => pointer = e.Pointer, handledEventsToo: true);

        player.Ui.DragTo(grip, grip + new Vector(60, 0));
        player.Ui.Input(_ => pointer!.Capture(null));
        player.Ui.Up(grip + new Vector(60, 0));
        player.Ui.Settle();
        player.Reopen();
        player.Run.Leave();

        var left = player.SavedLayout().Drawers.Single(drawer => drawer.Side == DrawerSide.Left);
        Assert.Equal(340, left.Size, 1.0);
    }

    [AvaloniaFact]
    public void When_the_panel_cannot_be_told_the_playthrough_closes_without_saving()
    {
        using var player = new PanelPlayer();
        player.Reopen();
        player.Press("tally-add");
        var saved = player.SaveFile;

        player.Press("tally-later");
        player.Ui.Settle();

        Assert.True(player.Run.InMenu);
        Assert.Contains("closed without saving", player.Run.Message);
        Assert.Equal(saved, player.SaveFile);
    }

    [AvaloniaFact]
    public void A_tab_dragged_to_another_drawer_stays_there_after_reopening()
    {
        using var player = new PanelPlayer();
        var from = player.Middle("tab-tally");

        player.Ui.Drag(from, player.Middle("tab-faulty"));
        player.Ui.Settle();

        Assert.Same(Tabs(player, "faulty"), Tabs(player, "tally"));

        player.Reopen();

        Assert.Same(Tabs(player, "faulty"), Tabs(player, "tally"));
        player.Run.Leave();
        var bottom = player.SavedLayout().Drawers.Single(drawer => drawer.Side == DrawerSide.Bottom);
        Assert.Equal(["faulty", "tally"], bottom.Groups.Single().Panels);
    }

    [AvaloniaFact]
    public void A_tab_dropped_on_the_end_of_a_body_makes_a_group_beside_the_first()
    {
        using var player = new PanelPlayer();

        player.Ui.DragTo(player.Middle("tab-tally"), player.Middle("tab-faulty"));
        var zone = player.Middle("zone-bottom-end");
        player.Ui.Input(window => window.MouseMove(zone, RawInputModifiers.LeftMouseButton));
        player.Ui.Up(zone);
        player.Ui.Settle();

        Assert.True(player.Sees("tally-count"));
        Assert.True(player.Sees("faulty-body"));
        player.Run.Leave();
        var bottom = player.SavedLayout().Drawers.Single(drawer => drawer.Side == DrawerSide.Bottom);
        Assert.Equal([["faulty"], ["tally"]], bottom.Groups.Select(group => group.Panels));
    }

    [AvaloniaFact]
    public void The_line_between_two_groups_is_dragged_to_share_the_drawer()
    {
        using var player = new PanelPlayer();
        player.Ui.DragTo(player.Middle("tab-tally"), player.Middle("tab-faulty"));
        var zone = player.Middle("zone-bottom-end");
        player.Ui.Input(window => window.MouseMove(zone, RawInputModifiers.LeftMouseButton));
        player.Ui.Up(zone);
        player.Ui.Settle();
        var handle = player.Run.Window.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("handle") && border.Cursor is not null
                && border.IsEffectivelyVisible && border.Name is null);
        var at = handle.TranslatePoint(new(handle.Bounds.Width / 2, handle.Bounds.Height / 2), player.Run.Window)!.Value;

        // Far past the end: the second group keeps the least a group has.
        player.Ui.Drag(at, at + new Vector(1000, 0));
        player.Ui.Settle();

        player.Run.Leave();
        var shares = player.SavedLayout().Drawers.Single(drawer => drawer.Side == DrawerSide.Bottom)
            .Groups.Select(group => group.Share).ToList();
        Assert.True(shares[0] > shares[1], string.Join(' ', shares));
    }

    [AvaloniaFact]
    public void Sizes_folding_and_closed_panels_are_saved_with_the_playthrough()
    {
        using var player = new PanelPlayer();
        var grip = player.Middle("grip-left");

        player.Ui.Drag(grip, grip + new Vector(60, 0));
        player.Press("tab-faulty");
        player.Press("close-fragile");
        player.Reopen();

        Assert.False(player.Sees("faulty-body"));
        Assert.False(player.Sees("tab-fragile"));
        player.Run.Leave();
        var layout = player.SavedLayout();
        Assert.Equal(340, layout.Drawers.Single(drawer => drawer.Side == DrawerSide.Left).Size, 1.0);
        Assert.False(layout.Drawers.Single(drawer => drawer.Side == DrawerSide.Bottom).IsOpen);
        Assert.Equal(["fragile"], layout.ClosedPanels);
    }

    [AvaloniaFact]
    public void A_copy_taken_in_hand_from_a_panel_is_dragged_to_the_workbench()
    {
        using var player = new PanelPlayer();
        var ui = player.Ui;

        ui.Drag(player.Middle("tally-take"), ui.OnScreen(new(1000, 1500)));
        ui.Settle();

        Assert.Equal(["breadboard"], ui.Build.Parts.Select(part => part.PartId));
        Assert.Null(ui.State.Hand.Part);
    }

    [AvaloniaFact]
    public void A_click_takes_a_copy_in_hand_and_a_second_one_puts_it_back()
    {
        using var player = new PanelPlayer();

        player.Press("tally-take");

        Assert.Equal("breadboard", player.Ui.State.Hand.Part!.Id);
        Assert.Equal("breadboard", player.Text("tally-hand"));

        player.Press("tally-take");

        Assert.Null(player.Ui.State.Hand.Part);
        Assert.Equal("", player.Text("tally-hand"));
    }

    [AvaloniaFact]
    public void A_part_a_panel_points_at_is_brought_to_the_middle_and_outlined()
    {
        using var player = new PanelPlayer();
        var ui = player.Ui;
        ui.Take("breadboard");
        ui.Click(new PaintPoint(1000, 1500));
        ui.Settle();
        var board = ui.State.Layout.Parts.Single();

        player.Press("tally-show");

        var workbench = ui.Find<Panel>("Viewport");
        var middle = workbench.TranslatePoint(new(workbench.Bounds.Width / 2, workbench.Bounds.Height / 2), ui.Window)!.Value;
        var seen = ui.OnScreen(board.Bounds.Centre);
        Assert.Equal(middle.X, seen.X, 1.0);
        Assert.Equal(middle.Y, seen.Y, 1.0);
        Assert.NotNull(ui.Effects.Pointed);

        ui.Click(seen);

        Assert.Null(ui.Effects.Pointed);
    }

    [AvaloniaFact]
    public void The_keys_of_a_field_of_a_panel_do_not_reach_the_workbench()
    {
        using var player = new PanelPlayer();
        var ui = player.Ui;
        ui.Take("breadboard");
        ui.Click(new PaintPoint(1000, 1500));
        ui.Settle();
        ui.Click(new PaintPoint(1000, 1500));
        Assert.NotNull(ui.State.Selection.Item);

        player.Press("tally-note");
        ui.Key(PhysicalKey.Delete);
        ui.Settle();

        Assert.Single(ui.Build.Parts);

        ui.Click(new PaintPoint(1000, 1500));
        ui.Key(PhysicalKey.Delete);
        ui.Settle();

        Assert.Empty(ui.Build.Parts);
    }

    [AvaloniaFact]
    public void The_window_with_panels_and_one_that_failed()
    {
        using var player = new PanelPlayer();
        var ui = player.Ui;
        ui.Take("breadboard");
        ui.Click(new PaintPoint(1000, 1500));
        ui.Settle();
        player.Press("tally-add");
        player.Press("tally-fit");
        CaptureTests.Capture(ui.Window, "drawers.png");

        ui.Press("ViewItems");
        CaptureTests.Capture(ui.Window, "drawers-menu.png");
        ui.Press("ViewItems");

        player.Press("faulty-click");

        CaptureTests.Capture(ui.Window, "drawers-failed.png");
        Assert.True(player.Sees("gauge-note"));
    }
}
