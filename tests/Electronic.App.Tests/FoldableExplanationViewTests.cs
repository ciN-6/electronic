using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Electronic.App.Explanations;
using Electronic.App.Workbenches;
using Electronic.Contract.Panels;
using Reading = Electronic.App.Tests.ExplanationViewTests.Reading;

namespace Electronic.App.Tests;

/// <summary>The Sections of an explanation, which the player opens and closes under its level-2 headings.</summary>
/// <remarks>Brought over from FoldableExplanationViewTests.cs in V1 (6502-builder, d64d345).</remarks>
public sealed class FoldableExplanationViewTests
{
    private const string Sectioned = """
        # A title

        An introduction.

        ## First

        Body one.

        ## Second, with a heading far too long for a drawer of three hundred and forty pixels to hold on one line

        3. three
        4. four

        ## Third, about the [chip](part:w65c02s)

        Body three.
        """;

    [AvaloniaFact]
    public void The_first_Section_alone_is_open_and_what_precedes_it_is_always_shown()
    {
        using var reading = new Reading("sectioned", Sectioned);
        var view = reading.View;

        Assert.Equal(3, Toggles(view).Count);
        Assert.Equal([true, false, false], Open(view));
        Assert.Equal(["▾", "▸", "▸"], Marks(view));
        Assert.Equal(["A title", "An introduction.", "Body one."],
            Shown(view).Where(text => text is "A title" or "An introduction." or "Body one." or "Body three."));
        Assert.DoesNotContain("three", Shown(view));
        reading.AssertFits();
        CaptureTests.Capture(reading.Ui.Window, "sections.png");
    }

    [AvaloniaFact]
    public void A_click_on_a_heading_opens_and_closes_its_Section_and_no_other()
    {
        using var reading = new Reading("sectioned", Sectioned);
        var view = reading.View;
        var bodies = Bodies(view);

        Click(reading, 1);

        Assert.Equal([true, true, false], Open(view));
        Assert.Equal(["▾", "▾", "▸"], Marks(view));

        Click(reading, 0);

        Assert.Equal([false, true, false], Open(view));
        Assert.Contains("An introduction.", Shown(view));
        // Shown or hidden, never made again.
        Assert.Equal(bodies, Bodies(view));
        CaptureTests.Capture(reading.Ui.Window, "sections-toggled.png");
    }

    [AvaloniaFact]
    public void The_numbers_of_a_list_in_a_Section_follow_on()
    {
        using var reading = new Reading("sectioned", Sectioned);

        Click(reading, 1);

        Assert.Equal(["3.", "4."], reading.View.GetVisualDescendants().OfType<TextBlock>()
            .Where(text => text.Classes.Contains("marker")).Select(text => text.Text));
    }

    [AvaloniaFact]
    public void A_heading_is_wrapped_within_the_drawer()
    {
        using var reading = new Reading("sectioned", Sectioned);

        var heading = Toggles(reading.View)[1].GetVisualDescendants().OfType<ExplanationTextBlock>().Single();

        Assert.True(heading.TextLayout.TextLines.Count > 1);
        reading.AssertFits();
    }

    [AvaloniaFact]
    public void Enter_and_Space_toggle_the_focused_heading_and_go_no_further()
    {
        using var reading = new Reading("sectioned", Sectioned);
        var ui = reading.Ui;
        var passedOn = new List<Key>();
        ui.Window.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (!e.Handled)
                passedOn.Add(e.Key);
        }, RoutingStrategies.Bubble, handledEventsToo: true);
        ui.Take("w65c02s");
        Assert.True(Toggles(reading.View)[1].Focus());

        ui.Key(PhysicalKey.Enter);
        ui.Settle();
        Assert.Equal([true, true, false], Open(reading.View));
        ui.Key(PhysicalKey.Space);
        ui.Settle();
        Assert.Equal([true, false, false], Open(reading.View));
        ui.Key(PhysicalKey.Space);
        ui.Settle();
        ui.Key(PhysicalKey.Enter);
        ui.Settle();
        Assert.Equal([true, false, false], Open(reading.View));
        Assert.True(Toggles(reading.View)[1].IsFocused);
        Assert.Empty(passedOn);

        // The other keys stay the workbench's.
        ui.Key(PhysicalKey.Escape);
        ui.Settle();
        Assert.Null(ui.State.Hand.Part);
    }

    [AvaloniaFact]
    public void A_heading_says_to_an_assistive_tool_what_it_is_and_whether_it_is_open()
    {
        using var reading = new Reading("sectioned", Sectioned);
        var first = Toggles(reading.View)[0];

        Assert.Equal("First", AutomationProperties.GetName(first));
        var peer = ControlAutomationPeer.CreatePeerForElement(first);
        Assert.Equal(ToggleState.On, ((IToggleProvider)peer).ToggleState);
    }

    [AvaloniaFact]
    public void A_link_in_a_heading_points_at_its_part_and_leaves_the_Section_as_it_is()
    {
        using var reading = new Reading("sectioned", Sectioned);
        var link = reading.Link(new ReferenceTarget("w65c02s"));

        reading.Ui.Move(link);
        reading.Ui.Settle();
        Assert.Equal("w65c02s", Pointed(reading.Ui).Single());

        reading.Ui.Click(link);
        reading.Ui.Settle();
        Assert.Equal([true, false, false], Open(reading.View));

        // Beside the link, the heading toggles.
        var heading = Toggles(reading.View)[2].GetVisualDescendants().OfType<ExplanationTextBlock>().Single();
        reading.Ui.Click(heading.TranslatePoint(new(10, heading.Bounds.Height / 2), reading.Ui.Window)!.Value);
        reading.Ui.Settle();
        Assert.Equal([true, false, true], Open(reading.View));
    }

    // A mod compiled against an earlier minor version calls it: a minor version breaks nobody.
    [Fact]
    public void The_contract_keeps_the_method_that_takes_the_document_alone() =>
        Assert.NotNull(typeof(IPanelContext).GetMethod(nameof(IPanelContext.Explanation), [typeof(string)]));

    [AvaloniaFact]
    public void An_explanation_without_Sections_is_shown_whole()
    {
        using var reading = new Reading("flat", "# A title\n\nAll of it.");

        Assert.Empty(Toggles(reading.View));
        Assert.Equal(["A title", "All of it."], Shown(reading.View));
    }

    [AvaloniaFact]
    public void The_Sections_given_are_shown_open_and_each_toggle_is_told_with_all_that_are_open()
    {
        var told = new List<IReadOnlyList<int>>();
        var view = View(new([2, 7, -1], told.Add));
        var window = new Window { Content = view };
        window.Show();

        Assert.Equal([false, false, true], Open(view));
        Assert.Empty(told);

        Toggles(view)[0].IsChecked = true;
        Toggles(view)[2].IsChecked = false;
        Toggles(view)[0].IsChecked = false;

        Assert.Equal([[0, 2], [0], []], told);
        Assert.Equal([false, false, false], Open(view));
        window.Close();
    }

    [AvaloniaFact]
    public void Sections_given_empty_are_all_closed_and_none_given_opens_the_first()
    {
        Assert.Equal([false, false, false], Open(Laid(View(new([], _ => { })))));
        Assert.Equal([true, false, false], Open(Laid(View(new(null, _ => { })))));
    }

    private static ExplanationView View(ExplanationSections sections) => new(
        ExplanationReader.Read(Sectioned, _ => 40), message => message.Key, _ => { }, _ => { }, sections);

    private static ExplanationView Laid(ExplanationView view)
    {
        var window = new Window { Content = view };
        window.Show();
        return view;
    }

    private static void Click(Reading reading, int rank)
    {
        var mark = Toggles(reading.View)[rank].GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Classes.Contains("mark"));
        reading.Ui.Click(mark.TranslatePoint(new(mark.Bounds.Width / 2, mark.Bounds.Height / 2), reading.Ui.Window)!.Value);
        reading.Ui.Settle();
    }

    private static List<ToggleButton> Toggles(Control view) => view.GetVisualDescendants().OfType<ToggleButton>()
        .Where(toggle => toggle.Classes.Contains("section-toggle")).ToList();

    private static List<Control> Bodies(Control view) => view.GetVisualDescendants().OfType<Control>()
        .Where(body => body.Classes.Contains("section-body")).ToList();

    private static IEnumerable<bool> Open(Control view) => Bodies(view).Select(body => body.IsVisible);

    private static IEnumerable<string?> Marks(Control view) => view.GetVisualDescendants().OfType<TextBlock>()
        .Where(text => text.Classes.Contains("mark")).Select(text => text.Text);

    private static IEnumerable<string> Shown(Control view) => view.GetVisualDescendants().OfType<ExplanationTextBlock>()
        .Where(text => text.IsEffectivelyVisible).Select(text => text.Inlines!.Text!);

    private static IEnumerable<string> Pointed(Ui ui) => ui.Find<ItemsControl>("PartsList").Items.Cast<PartLine>()
        .Where(line => line.IsPointed).Select(line => line.Choice.Part.Id);
}
