using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using System.Text.Json.Nodes;
using Avalonia.VisualTree;
using Electronic.App.Explanations;
using Electronic.App.Workbenches;
using Electronic.Integration.Tests;

namespace Electronic.App.Tests;

/// <summary>The Instruction panel of <c>core</c> in a Career, with the mods the program ships, driven with the mouse.</summary>
/// <remarks>After InstructionPanelViewTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class InstructionPanelViewTests
{
    [AvaloniaFact]
    public void A_new_Career_shows_the_trial_tech_in_the_right_drawer()
    {
        using var player = new CareerPlayer();

        Assert.True(player.Sees("tab-instruction"));
        Assert.Equal("A hard-wired NOP", player.Text("tech-name"));
        Assert.False(player.Sees("tech-choice"));
        Assert.Equal("A hard-wired NOP", Heading(player));
        Assert.Equal("Three LEDs count", player.Text("trial-name-nop"));
        Assert.Equal("0 / 16", player.Text("trial-nop"));
        Assert.False(player.Sees("succeeded"));
        Assert.Equal("0 / 9", player.Text("place-resistor-1k"));
        Assert.Equal("Buy what is missing: $28.30", Buy(player));
        Assert.False(player.Sees("buy-refusal"));
        CaptureTests.Capture(player.Ui.Window, "71-start.png");
    }

    [AvaloniaFact]
    public void Buying_what_is_missing_fills_the_Inventory_and_the_count_follows_the_build()
    {
        using var player = new CareerPlayer();

        player.Press("buy-missing");

        Assert.False(player.Look<Button>("buy-missing")!.IsEffectivelyEnabled);
        Assert.Equal("Buy what is missing", Buy(player));
        player.Show("inventory");
        Assert.Equal("×9", player.Text("count-resistor-1k-standard"));

        player.Place(new("board", new("breadboard", "standard"), [], NopBuild.BoardAt));

        Assert.Equal("1 / 1", player.Text("place-breadboard"));
    }

    [AvaloniaFact]
    public void A_purchase_that_would_be_refused_says_why_beside_its_button()
    {
        using var player = new CareerPlayer(data => data.SoldOut(), "sold-out");

        Assert.Equal("LED, red is not for sale at this grade.", player.Text("buy-refusal"));
        Assert.False(player.Look<Button>("buy-missing")!.IsEffectivelyEnabled);
    }

    [AvaloniaFact]
    public void The_explanation_scrolls_under_the_trial_and_the_parts_and_is_laid_out_once()
    {
        using var player = new CareerPlayer();
        var view = Explanation(player);
        var scroller = player.Look<ScrollViewer>("explanation")!;
        var trial = player.Middle("trial-nop");
        var buy = player.Middle("buy-missing");

        player.Ui.Input(window => window.MouseWheel(player.Middle("explanation"), new(0, -5)));
        player.Ui.Settle();

        Assert.True(scroller.Offset.Y > 0);
        Assert.Equal(trial, player.Middle("trial-nop"));
        Assert.Equal(buy, player.Middle("buy-missing"));
        var offset = scroller.Offset;

        player.Press("buy-missing");

        Assert.Same(view, Explanation(player));
        Assert.Equal(offset, scroller.Offset);
        // The explanation keeps at least half of the drawer.
        Assert.True(scroller.Bounds.Height > player.Look<Control>("panel-instruction")!.Bounds.Height * 0.4);
    }

    [AvaloniaFact]
    public void A_link_to_a_part_lights_its_line_in_the_Inventory()
    {
        using var player = new CareerPlayer();
        player.Press("buy-missing");
        player.Show("inventory");
        var link = Link(player, new ReferenceTarget("w65c02s"));

        player.Ui.Move(link);
        player.Ui.Settle();

        Assert.Equal(["stock-w65c02s-standard"], Pointed(player));

        player.Ui.Move(new Point(640, 500));
        player.Ui.Settle();

        Assert.Empty(Pointed(player));
    }

    [AvaloniaFact]
    public void With_several_techs_unlocked_the_player_chooses_which_one()
    {
        using var player = new CareerPlayer(data => data.FasterClock());
        var choice = player.Look<ComboBox>("tech-choice");
        Assert.NotNull(choice);
        Assert.False(player.Sees("tech-name"));
        // By id: the mod's tech comes first, and a new playthrough shows its first one.
        Assert.False(player.Sees("trial-nop"));

        player.Press("tech-choice");
        player.Ui.Key(PhysicalKey.ArrowDown);
        player.Ui.Key(PhysicalKey.Enter);
        player.Ui.Settle();

        Assert.True(player.Sees("trial-nop"));
        Assert.Equal("A hard-wired NOP", Heading(player));
    }

    [AvaloniaFact]
    public void Each_tech_finds_the_Sections_the_player_left_open_in_it()
    {
        using var player = new CareerPlayer(data => data.FasterClock("## One\n\nFirst.\n\n## Two\n\nSecond."));
        Choose(player, "faster");
        Assert.Equal([true, false], Open(player));
        Toggle(player, 1);
        Toggle(player, 0);

        Choose(player, "hard-wired-nop");

        // Never shown before: its first Section alone.
        Assert.Equal(0, Assert.Single(OpenRanks(player)));
        Toggle(player, 2);
        Choose(player, "faster");
        Assert.Equal([false, true], Open(player));

        player.Reopen();

        Assert.Equal([false, true], Open(player));
        Choose(player, "hard-wired-nop");
        Assert.Equal([0, 2], OpenRanks(player));
    }

    [AvaloniaFact]
    public void All_closed_stays_so_and_a_rank_the_explanation_has_no_more_is_ignored()
    {
        using var player = new CareerPlayer();
        Toggle(player, 0);

        player.Reopen();

        Assert.Empty(OpenRanks(player));

        player.Reopen(save =>
        {
            var json = JsonNode.Parse(save)!;
            Find(json, "openSections")!["hard-wired-nop"] = new JsonArray(1, 99);
            return json.ToJsonString();
        });

        Assert.Equal([1], OpenRanks(player));
        Toggle(player, 2);
        player.Reopen();
        Assert.Equal([1, 2], OpenRanks(player));
    }

    [AvaloniaFact]
    public void The_player_closes_the_parts_to_place_and_their_total_and_the_trial_stay()
    {
        using var player = new CareerPlayer(data => data.SoldOut(), "sold-out");
        Assert.True(player.Sees("buy-refusal"));
        Assert.False(player.Sees("parts-to-place-total"));

        player.Press("parts-to-place-toggle");

        Assert.False(player.Sees("place-breadboard"));
        Assert.False(player.Sees("buy-missing"));
        Assert.False(player.Sees("buy-refusal"));
        Assert.Equal("0 / 20", player.Text("parts-to-place-total"));
        Assert.True(player.Sees("trial-nop"));

        player.Reopen();

        Assert.False(player.Sees("place-breadboard"));
        Assert.Equal("0 / 20", player.Text("parts-to-place-total"));

        player.Press("parts-to-place-toggle");

        Assert.True(player.Sees("place-breadboard"));
        Assert.True(player.Sees("buy-refusal"));
        Assert.False(player.Sees("parts-to-place-total"));
    }

    [AvaloniaFact]
    public void A_part_placed_in_excess_does_not_count_in_the_total()
    {
        using var player = new CareerPlayer();
        player.Press("parts-to-place-toggle");
        player.Show("shop");
        player.Buy("breadboard-standard", 2);
        player.Show("inventory");
        player.Place(new("board", new("breadboard", "standard"), [], NopBuild.BoardAt));
        player.Place(new("spare", new("breadboard", "standard"), [], new(NopBuild.BoardAt.X, NopBuild.BoardAt.Y + 3000)));

        Assert.Equal("1 / 20", player.Text("parts-to-place-total"));
        player.Show("instruction");
        player.Press("parts-to-place-toggle");
        Assert.Equal("2 / 1", player.Text("place-breadboard"));
    }

    [AvaloniaFact]
    public void Enter_and_Space_open_and_close_the_parts_to_place()
    {
        using var player = new CareerPlayer();
        var title = player.Look<Button>("parts-to-place-toggle")!;
        Assert.True(title.Focus(NavigationMethod.Tab));

        foreach (var (key, shown) in new[]
        {
            (PhysicalKey.Enter, false), (PhysicalKey.Space, true), (PhysicalKey.Space, false), (PhysicalKey.Enter, true),
        })
        {
            player.Ui.Key(key);
            player.Ui.Settle();
            Assert.Equal(shown, player.Sees("buy-missing"));
            Assert.True(title.IsFocused);
        }
    }

    [AvaloniaFact]
    public void After_a_click_on_the_title_of_the_parts_to_place_Space_pans_the_workbench()
    {
        using var player = new CareerPlayer();

        player.Press("parts-to-place-toggle");
        AssertSpacePans(player);

        Assert.False(player.Sees("buy-missing"));
    }

    [AvaloniaFact]
    public void After_a_click_on_a_heading_Space_pans_the_workbench()
    {
        using var player = new CareerPlayer();

        Toggle(player, 0);
        AssertSpacePans(player);

        Assert.Empty(OpenRanks(player));
    }

    // Space held with a drag moves what is on the workbench, if the key got there.
    private static void AssertSpacePans(CareerPlayer player)
    {
        var ui = player.Ui;
        var before = ui.OnScreen(new(0, 0));
        var start = new Point(640, 500);
        var by = new Vector(40, 25);

        ui.Input(window => window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None));
        ui.Drag(start, start + by);
        ui.Input(window => window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None));
        ui.Settle();

        Assert.Equal(before + by, ui.OnScreen(new(0, 0)));
    }

    private static void Choose(CareerPlayer player, string tech)
    {
        var choice = player.Look<ComboBox>("tech-choice")!;
        choice.SelectedIndex = choice.Items.Cast<Control>().ToList().FindIndex(item => (string?)item.Tag == tech);
        player.Ui.Settle();
    }

    private static List<ToggleButton> Toggles(CareerPlayer player) => Explanation(player).GetVisualDescendants()
        .OfType<ToggleButton>().Where(toggle => toggle.Classes.Contains("section-toggle")).ToList();

    private static IEnumerable<bool> Open(CareerPlayer player) => Toggles(player).Select(toggle => toggle.IsChecked == true);

    private static IEnumerable<int> OpenRanks(CareerPlayer player) =>
        Open(player).Select((open, rank) => (open, rank)).Where(each => each.open).Select(each => each.rank);

    private static void Toggle(CareerPlayer player, int rank)
    {
        var toggle = Toggles(player)[rank];
        toggle.BringIntoView();
        player.Ui.Frame();
        player.Ui.Click(toggle.TranslatePoint(new(8, 8), player.Ui.Window)!.Value);
        player.Ui.Settle();
    }

    // The member of that name, wherever the save keeps it.
    private static JsonNode? Find(JsonNode? node, string name) => node switch
    {
        JsonObject owner => owner[name] ?? owner.Select(each => Find(each.Value, name)).FirstOrDefault(found => found is not null),
        JsonArray array => array.Select(each => Find(each, name)).FirstOrDefault(found => found is not null),
        _ => null,
    };

    private static string Buy(CareerPlayer player) => (string)player.Look<Button>("buy-missing")!.Content!;

    private static ExplanationView Explanation(CareerPlayer player) =>
        player.Look<Control>("panel-instruction")!.GetVisualDescendants().OfType<ExplanationView>().Single();

    private static string Heading(CareerPlayer player) => Explanation(player).GetVisualDescendants()
        .OfType<ExplanationTextBlock>().First(text => text.Classes.Contains("heading1")).Inlines!.Text!;

    private static IEnumerable<string> Pointed(CareerPlayer player) => player.Look<StackPanel>("lines")!.Children
        .Where(line => line.Classes.Contains("pointed")).Select(line => line.Name!);

    private static Point Link(CareerPlayer player, ReferenceTarget target)
    {
        var (block, start) = Explanation(player).GetVisualDescendants().OfType<ExplanationTextBlock>()
            .SelectMany(block => block.References.Where(each => each.Target == target).Select(each => (block, each.Start)))
            .First();
        block.BringIntoView();
        player.Ui.Frame();
        var letter = block.TextLayout.HitTestTextPosition(start);
        return block.TranslatePoint(letter.Center, player.Ui.Window)!.Value;
    }
}
