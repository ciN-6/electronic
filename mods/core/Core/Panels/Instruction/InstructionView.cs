using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Core.Contract;
using Core.Panels.Shared;
using Electronic.Contract;
using Electronic.Contract.Panels;

namespace Core.Panels.Instruction;

/// <summary>
/// The view of the Instruction panel. Under the choice of the tech, its trials, records and parts to place take at most
/// half of the height and scroll by themselves past that; the explanation scrolls under them. An explanation is laid out
/// once for each tech shown, and keeps where the player was in it. The player closes the parts to place, and Sections of
/// the explanation; the Career keeps both for each tech.
/// </summary>
/// <remarks>The list the player closes and the Sections kept are brought over from InstructionPanelState.cs in V1 (6502-builder, d64d345).</remarks>
internal sealed class InstructionView : DockPanel
{
    private readonly IPanelContext _context;
    private readonly Dictionary<string, TechData> _techs;
    private readonly Dictionary<string, IValidation> _validations;
    private readonly PartNames _names;
    private readonly Dictionary<string, ScrollViewer> _explanations = new(StringComparer.Ordinal);

    private readonly StackPanel _head = new() { Spacing = 8, Margin = new(12, 8, 12, 4) };
    private readonly TextBlock _name = PanelLook.Text();
    private readonly ComboBox _choice = new() { Name = "tech-choice", HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly StackPanel _progress = new() { Spacing = 6, Margin = new(12, 0, 12, 8) };
    private readonly Border _progressFrame;
    private readonly Decorator _explanation = new();

    // Made again only when what is listed changes; their texts follow the state.
    private readonly List<Action<CareerState>> _follow = [];
    private string? _listed;
    private string? _choices;
    private bool _filling;

    public InstructionView(IPanelContext context)
    {
        _context = context;
        _techs = context.Items(CorePoints.Techs).ToDictionary(tech => tech.Id, tech => tech.Item, StringComparer.Ordinal);
        _validations = context.Items(CorePoints.Validations)
            .ToDictionary(each => each.Id, each => each.Item, StringComparer.Ordinal);
        _names = new(context);

        _name.Name = "tech-name";
        _name.FontSize = 18;
        _name.FontWeight = FontWeight.Bold;
        _choice.SelectionChanged += (_, _) =>
        {
            if (!_filling && _choice.SelectedItem is Control { Tag: string tech })
                _context.Send(new ShowTech(tech));
        };
        _head.Children.Add(_name);
        _head.Children.Add(_choice);
        SetDock(_head, Avalonia.Controls.Dock.Top);
        Children.Add(_head);

        _progressFrame = new()
        {
            BorderThickness = new(0, 0, 0, 2),
            Child = new ScrollViewer
            {
                Name = "progress",
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _progress,
            },
        };
        _progressFrame[!Border.BorderBrushProperty] =
            new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension(PaletteRoles.SubtleBorder);
        SetDock(_progressFrame, Avalonia.Controls.Dock.Top);
        Children.Add(_progressFrame);
        Children.Add(_explanation);

        // In a short drawer the progress takes at most as much height as it leaves the explanation.
        SizeChanged += (_, e) => _progressFrame.MaxHeight = Math.Max(0, (e.NewSize.Height - _head.Bounds.Height) / 2);

        context.StateChanged += Show;
        Show();
    }

    private void Show()
    {
        if (_context.State.Find<CareerState>() is not { } career)
            return;

        var shown = career.ShownTech is { } id ? _techs.GetValueOrDefault(id) : null;
        ShowChoice(career, shown);
        _progressFrame.IsVisible = shown is not null;
        if (shown is null)
        {
            _explanation.Child = null;
            return;
        }

        if (_listed != shown.Id)
        {
            _listed = shown.Id;
            List(shown);
            _explanation.Child = Explanation(career, shown.Id);
        }

        foreach (var follow in _follow)
            follow(career);
    }

    // With a single tech unlocked there is nothing to choose: its name alone is shown.
    private void ShowChoice(CareerState career, TechData? shown)
    {
        var several = career.UnlockedTechs.Count > 1;
        _choice.IsVisible = several;
        _name.IsVisible = !several && shown is not null;
        _name.Text = shown is null ? "" : TechName(shown.Id);
        if (!several)
            return;

        var key = string.Join(' ', career.UnlockedTechs) + "|" + string.Join(' ', career.NewTechs) + "|"
            + string.Join(' ', career.SucceededTechs);
        _filling = true;
        if (_choices != key)
        {
            _choices = key;
            _choice.ItemsSource = career.UnlockedTechs.Select(tech => Choice(career, tech)).ToList();
        }

        _choice.SelectedIndex = shown is null ? -1 : career.UnlockedTechs.ToList().IndexOf(shown.Id);
        _filling = false;
    }

    private TextBlock Choice(CareerState career, string tech)
    {
        var text = TechName(tech);
        if (career.SucceededTechs.Contains(tech))
            text = $"✓ {text}";
        if (career.NewTechs.Contains(tech))
            text = $"{text} ({Say("core.tech.new")})";
        return new() { Text = text, Tag = tech, Name = $"choice-{tech}" };
    }

    private void List(TechData tech)
    {
        _follow.Clear();
        _progress.Children.Clear();
        Succeeded(tech);
        foreach (var validation in tech.SuccessConditions.Select(condition => condition.ValidationId).Distinct())
            Validation(tech, validation);
        if (tech.PartsToPlace.Count > 0)
            PartsToPlace(tech);
    }

    private void Succeeded(TechData tech)
    {
        var mark = PanelLook.Text(PaletteRoles.Accent);
        mark.Name = "succeeded";
        mark.Text = $"✓ {Say("core.tech.succeeded")}";
        mark.FontSize = 18;
        mark.FontWeight = FontWeight.Bold;
        _progress.Children.Add(mark);
        _follow.Add(career => mark.IsVisible = career.SucceededTechs.Contains(tech.Id));
    }

    // The trial while the condition is unmet, the record once it is met.
    private void Validation(TechData tech, string id)
    {
        if (!_validations.TryGetValue(id, out var validation))
            return;

        var name = PanelLook.Text();
        name.Name = $"trial-name-{id}";
        name.Text = Say($"validation.{id}");
        var count = PanelLook.Text();
        count.Name = $"trial-{id}";
        Grid.SetColumn(count, 1);
        var title = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 8, Children = { name, count } };
        var cells = new TrialCells { Name = $"cells-{id}", HorizontalAlignment = HorizontalAlignment.Left };
        var record = PanelLook.Text(PaletteRoles.Accent);
        record.Name = $"record-{id}";
        _progress.Children.Add(new StackPanel { Spacing = 4, Children = { title, cells, record } });

        _follow.Add(career =>
        {
            var trial = career.Trials.FirstOrDefault(each => each.TechId == tech.Id && each.ValidationId == id);
            var met = career.Records.FirstOrDefault(each => each.TechId == tech.Id && each.ValidationId == id);
            count.IsVisible = cells.IsVisible = trial is not null;
            if (trial is not null)
            {
                count.Text = Say("core.tech.work-units",
                    MessageArgument.Number("done", trial.WorkUnits), MessageArgument.Number("length", trial.Length));
                cells.Show(trial.WorkUnits, trial.Length);
            }

            record.IsVisible = met is not null;
            if (met is not null)
            {
                var values = validation.Metrics.SelectMany(metric => met.Values.Where(value => value.Metric == metric.Id))
                    .Select(value => Say($"metric.{value.Metric}",
                        MessageArgument.Raw("value", value.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))));
                record.Text = $"{Say("core.tech.record")}: {string.Join(", ", values)}";
            }
        });
    }

    private void PartsToPlace(TechData tech)
    {
        var list = new StackPanel { Spacing = 6 };
        _progress.Children.Add(PartsToPlaceTitle(tech, list));
        _progress.Children.Add(list);

        // One line each, the counts in a column the eye can run down.
        var parts = new StackPanel { Spacing = 2 };
        foreach (var wanted in tech.PartsToPlace)
        {
            var name = PanelLook.Text();
            name.Text = _names.Of(wanted.PartId);
            var count = PanelLook.Text();
            count.Name = $"place-{wanted.PartId}";
            Grid.SetColumn(count, 1);
            parts.Children.Add(new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 8, Children = { name, count } });
            _follow.Add(career =>
            {
                if (Parts(career, tech)?.Parts.FirstOrDefault(each => each.PartId == wanted.PartId) is not { } part)
                    return;

                count.Text = Say("core.tech.part-count",
                    MessageArgument.Number("placed", part.Placed), MessageArgument.Number("wanted", part.Wanted));
                var role = part.Placed >= part.Wanted ? PaletteRoles.Accent : PaletteRoles.Text;
                PanelLook.Paint(name, role);
                PanelLook.Paint(count, role);
            });
        }

        list.Children.Add(parts);

        // Not focusable: the keys stay the workbench's.
        var buy = new Button { Name = "buy-missing", Focusable = false, BorderThickness = new(2) };
        buy.Click += (_, _) => _context.Send(new BuyMissingParts(tech.Id));
        var refusal = PanelLook.Text(PaletteRoles.TroubleText);
        refusal.Name = "buy-refusal";
        list.Children.Add(buy);
        list.Children.Add(refusal);
        _follow.Add(career =>
        {
            var shopping = Parts(career, tech);
            var missing = shopping?.Parts.Any(part => part.Missing > 0) == true;
            buy.IsEnabled = missing && shopping!.Refusal is null;
            buy.Content = missing
                ? Say("core.tech.buy-missing-for", MessageArgument.Raw("price", Money.Format(_context, shopping!.Total)))
                : Say("core.tech.buy-missing");
            refusal.IsVisible = shopping?.Refusal is not null;
            refusal.Text = shopping?.Refusal is { } why ? _context.Text(why) : "";
        });
    }

    // The title opens and closes the list under it, and says how far along the player is while it is closed.
    private Button PartsToPlaceTitle(TechData tech, StackPanel list)
    {
        var mark = PanelLook.Text();
        mark.Width = 14;
        var title = PanelLook.Text();
        title.Text = Say("core.tech.parts-to-place");
        title.FontWeight = FontWeight.Bold;
        Grid.SetColumn(title, 1);
        var total = PanelLook.Text();
        total.Name = "parts-to-place-total";
        Grid.SetColumn(total, 2);
        var toggle = new Button
        {
            Name = "parts-to-place-toggle",
            Content = new Grid { ColumnDefinitions = new("Auto,*,Auto"), ColumnSpacing = 4, Children = { mark, title, total } },
            Background = Brushes.Transparent,
            BorderThickness = default,
            Padding = default,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        var closed = false;
        toggle.Click += (_, _) => _context.Send(new SetPartsToPlaceOpen(tech.Id, closed));
        // A click gives the keys back to the workbench, so that Space pans it. Reached by Tab, the title keeps them.
        toggle.AddHandler(
            PointerReleasedEvent, (_, _) => TopLevel.GetTopLevel(toggle)?.FocusManager?.Focus(null),
            handledEventsToo: true);
        _follow.Add(career =>
        {
            closed = career.ClosedPartsToPlace.Contains(tech.Id);
            list.IsVisible = !closed;
            total.IsVisible = closed;
            mark.Text = closed ? "▸" : "▾";
            // A part placed in excess does not make up for one missing.
            if (Parts(career, tech) is { } shopping)
            {
                total.Text = Say("core.tech.part-count",
                    MessageArgument.Number("placed", shopping.Parts.Sum(part => Math.Min(part.Placed, part.Wanted))),
                    MessageArgument.Number("wanted", shopping.Parts.Sum(part => part.Wanted)));
            }
        });
        return toggle;
    }

    private static TechParts? Parts(CareerState career, TechData tech) =>
        career.PartsToPlace.FirstOrDefault(each => each.TechId == tech.Id);

    private ScrollViewer Explanation(CareerState career, string tech)
    {
        if (!_explanations.TryGetValue(tech, out var view))
        {
            _explanations.Add(tech, view = new()
            {
                Name = "explanation",
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                // With no Sections kept for the tech, it was never touched: the first one is open.
                Content = _context.Explanation($"techs/{tech}", new(
                    career.OpenSections.FirstOrDefault(each => each.TechId == tech)?.Open,
                    open => _context.Send(new SetOpenSections(tech, open)))),
            });
        }

        return view;
    }

    private string TechName(string tech) => _techs.TryGetValue(tech, out var data) ? Say(data.NameKey) : tech;

    private string Say(string key, params MessageArgument[] arguments) => _context.Text(new(key, arguments));
}
