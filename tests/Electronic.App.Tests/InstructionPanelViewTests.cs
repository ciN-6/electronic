using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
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
