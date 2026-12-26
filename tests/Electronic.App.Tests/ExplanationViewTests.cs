using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Electronic.App.Explanations;
using Electronic.App.Workbenches;
using Electronic.Contract;

namespace Electronic.App.Tests;

/// <summary>
/// An explanation as a mod's panel is given it, in its drawer: its layout, and where its links lead. With
/// ELECTRONIC_CAPTURE_DIR set, its picture is saved there.
/// </summary>
public sealed class ExplanationViewTests
{
    private const string Primer = """
        # A primer

        Seat the [chip](part:w65c02s), tie [RDY](pin:w65c02s/2) high and light an [LED](part:led-red).

        | Wire from | to | why it is there, said at some length so that the table is wider than a drawer |
        |---|---|---|
        | i11 | the bottom + rail | it holds the processor where it is when it is low |

        ```
        a line of code that is far too long for a drawer of three hundred and forty pixels: 0123456789 0123456789
        ```

        ### Too deep
        """;

    [AvaloniaFact]
    public void A_panel_is_given_the_text_laid_out_within_its_drawer()
    {
        using var reading = new Reading("primer", Primer);

        var view = reading.View;
        Assert.Equal("A primer", Text(view, "heading1"));
        Assert.Equal("Seat the chip, tie RDY high and light an LED.", Text(view, "paragraph"));
        Assert.Equal("[Line 13: only # and ## headings are shown.]", view.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Classes.Contains("unreadable")).Text);
        reading.AssertFits();
    }

    [AvaloniaFact]
    public void The_trial_techs_explanation_holds_in_its_drawer()
    {
        using var reading = new Reading("techs/hard-wired-nop", null);

        Assert.DoesNotContain(reading.View.GetVisualDescendants().OfType<TextBlock>(), text => text.Classes.Contains("unreadable"));
        reading.AssertFits();
        // Tall enough for the whole of it, in the picture.
        if (Environment.GetEnvironmentVariable("ELECTRONIC_CAPTURE_DIR") is { Length: > 0 })
        {
            reading.Ui.Window.Height = reading.View.Bounds.Height + 120;
            reading.Ui.Settle();
        }

        CaptureTests.Capture(reading.Ui.Window, "explanation.png");
    }

    [AvaloniaFact]
    public void A_text_no_mod_brings_is_said_to_be_missing()
    {
        using var reading = new Reading("techs/none", null);

        Assert.Equal(
            "No mod brings the text techs/none.",
            reading.Ui.Find<Control>("panel-reader").GetVisualDescendants().OfType<TextBlock>().First().Text);
    }

    [AvaloniaFact]
    public void A_link_under_the_pointer_lights_what_it_names_and_a_click_brings_it_to_the_middle()
    {
        using var reading = new Reading("primer", Primer);
        var ui = reading.Ui;
        var chip = reading.Link(new ReferenceTarget("w65c02s"));
        var pin = reading.Link(new ReferenceTarget("w65c02s", 2));

        // None placed yet: the line of the Parts list alone, and a click goes nowhere.
        var camera = ui.State.Camera.PanX;
        ui.Move(chip);
        Assert.Null(ui.Effects.Pointed);
        Assert.Equal(["w65c02s"], Pointed(ui));
        ui.Click(chip);
        Assert.Equal(camera, ui.State.Camera.PanX);
        ui.Move(new Point(5, 500));
        Assert.Empty(Pointed(ui));

        ui.Take("w65c02s");
        ui.Click(new PaintPoint(2000, 2000));
        ui.Settle();
        ui.Move(pin);
        Assert.Single(ui.Effects.Pointed!);
        Assert.Equal(["2 · RDY"], ui.Effects.PointedPins.Select(tag => tag.Text));
        ui.Move(new Point(5, 500));
        Assert.Null(ui.Effects.Pointed);

        ui.Click(chip);
        ui.Move(new Point(5, 500));
        Assert.Single(ui.Effects.Pointed!);
        var middle = ui.Find<Panel>("Viewport");
        var centre = middle.TranslatePoint(new(middle.Bounds.Width / 2, middle.Bounds.Height / 2), ui.Window)!.Value;
        var body = ui.State.Layout.Parts.Single().Bounds.Centre;
        Assert.True(Point.Distance(centre, ui.OnScreen(body)) < 2, $"{centre} {ui.OnScreen(body)}");
    }

    private static string Text(Control view, string kind) =>
        view.GetVisualDescendants().OfType<ExplanationTextBlock>().First(text => text.Classes.Contains(kind)).Inlines!.Text!;

    private static IEnumerable<string> Pointed(Ui ui) => ui.Find<ItemsControl>("PartsList").Items.Cast<PartLine>()
        .Where(line => line.IsPointed).Select(line => line.Choice.Part.Id);

    /// <summary>A new Sandbox playthrough whose right drawer, 340 pixels wide, shows one explanation.</summary>
    internal sealed class Reading : IDisposable
    {
        private readonly PlayerData _data = new();
        private readonly Run _run;

        public Reading(string document, string? markdown)
        {
            _data.Reader(document, markdown);
            _run = new(_data);
            _run.NewPlaythrough("Reading", "mod-reader");
            Ui.Settle();
            var grip = Ui.Find<Control>("grip-right");
            var at = grip.TranslatePoint(new(grip.Bounds.Width / 2, grip.Bounds.Height / 2), Ui.Window)!.Value;
            Ui.Drag(at, at + new Vector(20, 0));
            Ui.Settle();
        }

        public Ui Ui => _run.Ui;

        public ExplanationView View => Ui.Window.GetVisualDescendants().OfType<ExplanationView>().Single();

        public void AssertFits()
        {
            var view = View;
            Assert.InRange(view.Bounds.Width, 320, 340);
            foreach (var text in view.GetVisualDescendants().OfType<ExplanationTextBlock>())
            {
                var right = text.TranslatePoint(new(text.Bounds.Width, 0), view)!.Value.X;
                Assert.True(right <= view.Bounds.Width, $"{text.Inlines!.Text} ends at {right}");
            }
        }

        /// <summary>The middle of the first letter of the link to a target.</summary>
        public Point Link(ReferenceTarget target)
        {
            var (block, start) = View.GetVisualDescendants().OfType<ExplanationTextBlock>()
                .SelectMany(block => block.References.Where(each => each.Target == target).Select(each => (block, each.Start)))
                .First();
            block.BringIntoView();
            Ui.Frame();
            var letter = block.TextLayout.HitTestTextPosition(start);
            return block.TranslatePoint(letter.Center, Ui.Window)!.Value;
        }

        public void Dispose()
        {
            _run.Dispose();
            _data.Dispose();
        }
    }
}
