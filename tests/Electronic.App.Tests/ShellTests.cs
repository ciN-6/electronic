using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Electronic.Host;

namespace Electronic.App.Tests;

/// <summary>The window as a shell: one screen, and a message laid over it.</summary>
public sealed class ShellTests
{
    private readonly List<string> _chosen = [];

    private static Ui Open() => new(new Playthrough(TestParts.All, new DefaultMode()), TestParts.Texts);

    private void Ask(Ui ui, bool two = true)
    {
        ui.Window.Ask(
            "Something happened.", new("Stay", () => _chosen.Add("safe")),
            two ? new("Quit anyway", () => _chosen.Add("other")) : null);
        ui.Frame();
    }

    private static bool Shown(Ui ui) => ui.Window.GetVisualDescendants().OfType<MessagePanel>().Single().IsVisible;

    private static Point Middle(Ui ui, string name)
    {
        var control = ui.Find<Control>(name);
        return control.TranslatePoint(new(control.Bounds.Width / 2, control.Bounds.Height / 2), ui.Window)!.Value;
    }

    [AvaloniaFact]
    public void A_message_is_laid_over_the_screen_with_its_text_and_buttons()
    {
        var ui = Open();

        Ask(ui);

        Assert.True(Shown(ui));
        Assert.Equal("Something happened.", ui.Find<TextBlock>("MessageText").Text);
        Assert.True(ui.Find<Button>("SafeChoice").IsVisible);
        Assert.True(ui.Find<Button>("OtherChoice").IsVisible);
    }

    [AvaloniaFact]
    public void A_click_on_a_button_closes_the_message_and_does_what_it_says()
    {
        var ui = Open();
        Ask(ui);

        ui.Click(Middle(ui, "OtherChoice"));

        Assert.Equal(["other"], _chosen);
        Assert.False(Shown(ui));
    }

    [AvaloniaFact]
    public void Nothing_under_a_message_reacts_to_the_pointer()
    {
        var ui = Open();
        var power = Middle(ui, "PowerSwitch");
        var line = ui.Line("led");
        Ask(ui);

        ui.Click(power);
        ui.Click(line);

        Assert.Empty(ui.Logic.Sent);
        Assert.Null(ui.State.Hand.Part);
        Assert.True(Shown(ui));
    }

    [AvaloniaFact]
    public void Nothing_under_a_message_reacts_to_keys_and_Escape_takes_the_safe_choice()
    {
        var ui = Open();
        ui.Take("led");
        Ask(ui);

        ui.Key(PhysicalKey.Delete);
        ui.Key(PhysicalKey.Escape);

        Assert.Equal(["safe"], _chosen);
        Assert.False(Shown(ui));
        Assert.Equal("led", ui.State.Hand.Part!.Id);

        // With the message gone, Escape empties the hand again.
        ui.Key(PhysicalKey.Escape);
        Assert.Null(ui.State.Hand.Part);
    }

    [AvaloniaFact]
    public void Enter_takes_the_choice_the_arrows_are_on_which_starts_on_the_safe_one()
    {
        var ui = Open();

        Ask(ui);
        ui.Key(PhysicalKey.Enter);
        Ask(ui);
        ui.Key(PhysicalKey.ArrowRight);
        ui.Key(PhysicalKey.Enter);

        Assert.Equal(["safe", "other"], _chosen);
    }

    [AvaloniaFact]
    public void A_message_of_one_button_has_only_that_one()
    {
        var ui = Open();
        Ask(ui, two: false);

        ui.Key(PhysicalKey.ArrowRight);
        ui.Key(PhysicalKey.Enter);

        Assert.Equal(["safe"], _chosen);
    }

    [AvaloniaFact]
    public void A_button_of_a_message_gone_takes_no_more_keys()
    {
        var ui = Open();
        Ask(ui);

        ui.Key(PhysicalKey.Escape);
        ui.Key(PhysicalKey.Enter);
        ui.Key(PhysicalKey.Space);

        Assert.Equal(["safe"], _chosen);
    }

    [AvaloniaFact]
    public void The_top_bar_of_a_playthrough_asks_for_the_main_menu()
    {
        var ui = Open();

        ui.Click(Middle(ui, "MainMenu"));

        Assert.Equal(1, ui.MenuAsked);
    }

    [AvaloniaFact]
    public void A_playthrough_no_longer_shown_runs_no_frame()
    {
        var ui = Open();
        var other = new Screen();

        ui.Window.ShowScreen(other);
        ui.Frames(3);
        ui.Window.CaptureRenderedFrame();
        ui.Logic.Send(new Electronic.Host.Logic.SwitchPower(1000, true));
        ui.Frames(5);

        // Nobody takes the snapshots of the logic any more.
        Assert.Null(ui.Logic.Seen!.Run);
    }

    private sealed class Screen : Border, IScreen
    {
        public bool Press(Key key) => false;

        public void Release(Key key)
        {
        }
    }
}
