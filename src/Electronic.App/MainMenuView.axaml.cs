using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Electronic.Contract;
using Electronic.Host.Mods;
using Electronic.Host.Saves;

namespace Electronic.App;

/// <summary>
/// The screen the program opens on: New game, Saved games, Mods, Quit. Its pages are walked with the arrows, Enter and
/// Escape, or with the pointer, which puts the arrow on the row under it. It runs no code of a mod: what it says of them
/// comes from the catalog.
/// </summary>
/// <remarks>Brought over from MainMenuView.axaml.cs and MainMenuViewModel.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed partial class MainMenuView : UserControl, IScreen
{
    private enum Page
    {
        Main,
        NewPlaythrough,
        SavedPlaythroughs,
        Mods,
    }

    /// <summary>How the date of a save is said.</summary>
    public const string DateFormat = "d MMM yyyy, HH:mm";

    /// <summary>What the arrows can rest on, and what Enter does there.</summary>
    private sealed record Item(Control Control, Action Activate);

    private readonly ModCatalog _catalog;
    private readonly SaveFolder _saves;
    private readonly MessageFormatter _formatter;
    private readonly Action<string> _open;
    private readonly Action<string, IReadOnlySet<string>, string?> _start;
    private readonly Action _quit;

    // Top to bottom, then left to right.
    private readonly List<Item[]> _lines = [];
    private Page _page;
    private Item? _selected;

    // What the player chose for the new playthrough.
    private readonly HashSet<string> _ticked = new(StringComparer.Ordinal);
    private string _proposed = "";
    private string _name = "";
    private string? _mode;

    /// <summary>The id of the playthrough being renamed, if one is.</summary>
    private string? _renaming;

    /// <param name="open">Opens a saved playthrough, by its id.</param>
    /// <param name="start">Starts a new playthrough: its name, the ids of its mods, its game mode or null when they bring none.</param>
    public MainMenuView(
        ModCatalog catalog, SaveFolder saves, MessageFormatter formatter, Action<string> open,
        Action<string, IReadOnlySet<string>, string?> start, Action quit)
    {
        InitializeComponent();
        _catalog = catalog;
        _saves = saves;
        _formatter = formatter;
        _open = open;
        _start = start;
        _quit = quit;
        Title.Text = Say("app.title");
        AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Bubble, handledEventsToo: true);
        Show(Page.Main);
    }

    public bool Press(Key key)
    {
        switch (key)
        {
            case Key.Up:
                Move(-1);
                break;
            case Key.Down:
                Move(1);
                break;
            case Key.Left:
                Slide(-1);
                break;
            case Key.Right:
                Slide(1);
                break;
            case Key.Enter:
                _selected?.Activate();
                break;
            case Key.Escape:
                Back();
                break;
            default:
                return false;
        }

        return true;
    }

    public void Release(Key key)
    {
    }

    // ---- Pages. ----

    /// <param name="select">The name of what the arrow goes to; the first row of the page unless given.</param>
    private void Show(Page page, string? select = null)
    {
        _page = page;
        _lines.Clear();
        _selected = null;
        Body.Children.Clear();
        Footer.Children.Clear();
        Heading.IsVisible = page != Page.Main;
        Refusal.IsVisible = false;

        switch (page)
        {
            case Page.Main:
                MainPage();
                break;
            case Page.NewPlaythrough:
                Heading.Text = Say("menu.new-game");
                NewPlaythroughPage();
                break;
            case Page.SavedPlaythroughs:
                Heading.Text = Say("menu.saved-games");
                SavedPlaythroughsPage();
                break;
            case Page.Mods:
                Heading.Text = Say("menu.mods");
                ModsPage();
                break;
        }

        if (page != Page.Main)
            AddRow(Footer, "back", Say("menu.back"), Back);

        var items = _lines.SelectMany(line => line).ToList();
        Select(items.Find(item => item.Control.Name == select) ?? items[0]);
    }

    private void Back()
    {
        if (_renaming is { } renamed)
        {
            _renaming = null;
            Show(Page.SavedPlaythroughs, "rename-" + renamed);
            return;
        }

        if (_page == Page.Main)
            return;

        Show(Page.Main, _page switch { Page.NewPlaythrough => "new-game", Page.SavedPlaythroughs => "saved-games", _ => "mods" });
    }

    private void MainPage()
    {
        AddRow(Body, "new-game", Say("menu.new-game"), NewPlaythrough);
        AddRow(Body, "saved-games", Say("menu.saved-games"), () => Show(Page.SavedPlaythroughs));
        AddRow(Body, "mods", Say("menu.mods"), () => Show(Page.Mods));
        AddRow(Body, "quit", Say("menu.quit"), _quit);
    }

    private void NewPlaythrough()
    {
        _proposed = FreeName();
        _name = _proposed;
        _mode = null;
        _ticked.Clear();
        _ticked.UnionWith(_catalog.WithDependencies(
            _catalog.Mods.Where(mod => mod.Shipped && mod.Refusal is null).Select(mod => mod.Id)));
        Show(Page.NewPlaythrough);
    }

    private string FreeName()
    {
        var taken = _saves.List().Select(playthrough => playthrough.Name).ToHashSet(StringComparer.Ordinal);
        for (var number = 1; ; number++)
        {
            var name = _formatter.Format(new("menu.game-name", MessageArgument.Number("number", number)));
            if (!taken.Contains(name))
                return name;
        }
    }

    private void NewPlaythroughPage()
    {
        Body.Children.Add(Section(Say("menu.name")));
        var name = Box("name", _name);
        name.TextChanged += (_, _) => _name = name.Text ?? "";
        Body.Children.Add(name);
        _lines.Add([new(name, Start)]);

        Body.Children.Add(Section(Say("menu.mods")));
        if (_catalog.Mods.Count == 0)
            Body.Children.Add(Sentence(Say("menu.no-mod")));
        foreach (var mod in _catalog.Mods)
        {
            var row = AddRow(Body, "mod-" + mod.Id, ModLines(mod), () => Tick(mod.Id), mod.Refusal is null, Box());
            row.Classes.Set("ticked", mod.Refusal is null && _ticked.Contains(mod.Id));
        }

        var modes = _catalog.Modes(_ticked);
        if (modes.Count > 1)
        {
            Body.Children.Add(Section(Say("menu.game-mode")));
            var chosen = Mode(modes);
            foreach (var mode in modes)
            {
                var row = AddRow(Body, "mode-" + mode.Id, Text(mode.Name ?? mode.Id), () =>
                {
                    _mode = mode.Id;
                    Show(Page.NewPlaythrough, "mode-" + mode.Id);
                }, mark: Box(radio: true));
                row.Classes.Set("ticked", mode.Id == chosen);
            }
        }

        AddRow(Footer, "start", Say("menu.start"), Start);
    }

    private void Tick(string id)
    {
        if (_ticked.Contains(id))
            _ticked.ExceptWith(_catalog.WithDependents([id]));
        else
            _ticked.UnionWith(_catalog.WithDependencies([id]));
        Show(Page.NewPlaythrough, "mod-" + id);
    }

    /// <summary>The one chosen while its mod is ticked, else the first; null when the mods bring none.</summary>
    private string? Mode(IReadOnlyList<CatalogMode> modes) =>
        modes.Any(mode => mode.Id == _mode) ? _mode : modes.FirstOrDefault()?.Id;

    private void Start() => _start(
        string.IsNullOrWhiteSpace(_name) ? _proposed : _name.Trim(),
        _ticked.ToHashSet(StringComparer.Ordinal),
        Mode(_catalog.Modes(_ticked)));

    private void SavedPlaythroughsPage()
    {
        var playthroughs = _saves.List();
        if (playthroughs.Count == 0)
        {
            Body.Children.Add(Sentence(Say("menu.no-saved-game")));
            return;
        }

        var modes = _catalog.Modes(_catalog.Mods.Select(mod => mod.Id).ToHashSet(StringComparer.Ordinal));
        foreach (var playthrough in playthroughs)
        {
            if (playthrough.Status != SaveStatus.Ready)
            {
                var lines = new StackPanel { Spacing = 2, Children = { Text(playthrough.Id), Reason(playthrough.Refusal!) } };
                AddRow(Body, "save-" + playthrough.Id, lines, () => { }, enabled: false);
                continue;
            }

            if (playthrough.Id == _renaming)
            {
                var box = Box("rename-box", playthrough.Name!);
                Body.Children.Add(box);
                _lines.Add([new(box, () => Rename(playthrough.Id, box.Text))]);
                continue;
            }

            var columns = new Grid { ColumnDefinitions = new("*,Auto,Auto"), ColumnSpacing = 24 };
            var mode = modes.Count <= 1 ? ""
                : playthrough.Mode is not { } saved ? Say("menu.no-game-mode")
                : modes.FirstOrDefault(each => each.Id == saved.Id)?.Name ?? saved.Id;
            var date = playthrough.SavedAt!.Value.ToLocalTime().ToString(DateFormat, CultureInfo.InvariantCulture);
            var name = Text(playthrough.Name!);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            columns.Children.Add(name);
            columns.Children.Add(Quiet(mode, column: 1));
            columns.Children.Add(Quiet(date, column: 2));

            void Open() => _open(playthrough.Id);
            void StartRename()
            {
                _renaming = playthrough.Id;
                Show(Page.SavedPlaythroughs, "rename-box");
            }

            var open = Row("save-" + playthrough.Id, columns, Open);
            var rename = Row("rename-" + playthrough.Id, Text(Say("menu.rename")), StartRename);
            var line = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 8 };
            Grid.SetColumn(rename, 1);
            line.Children.Add(open);
            line.Children.Add(rename);
            Body.Children.Add(line);
            _lines.Add([new(open, Open), new(rename, StartRename)]);
        }
    }

    private void Rename(string id, string? name)
    {
        _renaming = null;
        var refusal = string.IsNullOrWhiteSpace(name) ? null : _saves.Rename(id, name.Trim());
        Show(Page.SavedPlaythroughs, "save-" + id);
        if (refusal is not null)
        {
            RefusalText.Text = _formatter.Format(refusal);
            Refusal.IsVisible = true;
        }
    }

    private void ModsPage()
    {
        if (_catalog.Mods.Count == 0)
            Body.Children.Add(Sentence(Say("menu.no-mod")));
        // Nothing to choose here: the arrow is there to scroll the list.
        foreach (var mod in _catalog.Mods)
            AddRow(Body, "mod-" + mod.Id, ModLines(mod), () => { });
    }

    private StackPanel ModLines(CatalogMod mod)
    {
        var title = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Children = { Text(mod.Name), Quiet(mod.Version ?? "") },
        };
        var lines = new StackPanel { Spacing = 2, Children = { title } };
        if (mod.Refusal is { } refusal)
            lines.Children.Add(Reason(refusal));
        return lines;
    }

    // ---- The arrow. ----

    private void Select(Item item, bool focus = true)
    {
        _selected?.Control.Classes.Remove("selected");
        _selected = item;
        item.Control.Classes.Add("selected");
        if (!focus)
            return;

        // A text box takes the focus with the arrow, and no other keeps it.
        if (item.Control is TextBox box)
        {
            box.Focus();
            box.SelectAll();
        }
        else
        {
            Focus();
        }

        Dispatcher.UIThread.Post(item.Control.BringIntoView);
    }

    private (int Line, int Column) At()
    {
        var line = _lines.FindIndex(each => each.Contains(_selected));
        return (line, Array.IndexOf(_lines[line], _selected));
    }

    /// <summary>To the row above or below; past the ends, the page scrolls to show what cannot be chosen.</summary>
    private void Move(int by)
    {
        if (_renaming is not null)
            return;

        var (line, column) = At();
        if (line + by < 0)
            Scroll.ScrollToHome();
        else if (line + by >= _lines.Count)
            Scroll.ScrollToEnd();
        else
            Select(_lines[line + by][Math.Min(column, _lines[line + by].Length - 1)]);
    }

    private void Slide(int by)
    {
        var (line, column) = At();
        if (column + by >= 0 && column + by < _lines[line].Length)
            Select(_lines[line][column + by]);
    }

    private Item? ItemOf(object? source) => (source as Visual)?.GetSelfAndVisualAncestors()
        .Select(visual => _lines.SelectMany(line => line).FirstOrDefault(item => item.Control == visual))
        .FirstOrDefault(item => item is not null);

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        // The focus stays where it is: the pointer passing by does not end a name being typed.
        if (_renaming is null && ItemOf(e.Source) is { Control: Button } item && item != _selected)
            Select(item, focus: false);
    }

    // ---- What the pages are made of. ----

    private string Say(string key) => _formatter.Format(new(key));

    private void AddRow(Panel to, string name, string label, Action activate) => AddRow(to, name, Text(label), activate);

    private Button AddRow(Panel to, string name, Control content, Action activate, bool enabled = true, Control? mark = null)
    {
        var row = Row(name, content, activate, mark);
        row.IsEnabled = enabled;
        to.Children.Add(row);
        if (enabled)
            _lines.Add([new(row, activate)]);
        return row;
    }

    private Button Row(string name, Control content, Action activate, Control? mark = null)
    {
        var arrow = new Avalonia.Controls.Shapes.Path
        {
            Classes = { "arrow" },
            Data = Geometry.Parse("M 0,0 L 8,6 L 0,12 Z"),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var grid = new Grid { ColumnDefinitions = new("28,Auto,*"), MinHeight = 36 };
        grid.Children.Add(arrow);
        if (mark is not null)
        {
            Grid.SetColumn(mark, 1);
            grid.Children.Add(mark);
        }

        content.VerticalAlignment = VerticalAlignment.Center;
        content.Margin = new(0, 6, 12, 6);
        Grid.SetColumn(content, 2);
        grid.Children.Add(content);

        // Not focusable: the keys are the menu's, and a focused button would take Enter for itself.
        var row = new Button { Name = name, Content = grid, Focusable = false, Classes = { "menu-row" } };
        row.Click += (_, _) =>
        {
            if (ItemOf(row) is { } item)
                Select(item, focus: false);
            activate();
        };
        return row;
    }

    private static Border Box(bool radio = false)
    {
        var box = new Border
        {
            Classes = { "box" },
            Child = new Border(),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new(0, 0, 12, 0),
        };
        box.Classes.Set("radio", radio);
        return box;
    }

    private TextBox Box(string name, string text)
    {
        var box = new TextBox { Name = name, Text = text, MaxLength = 60 };
        // The keys of the menu, before the box takes them for its own.
        box.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key is Key.Up or Key.Down or Key.Enter or Key.Escape)
                e.Handled = Press(e.Key);
        }, RoutingStrategies.Tunnel);
        box.GotFocus += (_, _) =>
        {
            if (ItemOf(box) is { } item && item != _selected)
                Select(item, focus: false);
        };
        return box;
    }

    private static TextBlock Text(string text) => new() { Text = text };

    private static TextBlock Quiet(string text, int column = 0)
    {
        var quiet = new TextBlock { Text = text, Classes = { "quiet" } };
        Grid.SetColumn(quiet, column);
        return quiet;
    }

    private static TextBlock Section(string text) => new() { Text = text, Classes = { "section" } };

    private static TextBlock Sentence(string text) =>
        new() { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new(28, 8, 0, 8) };

    private TextBlock Reason(Message reason) => new() { Text = _formatter.Format(reason), Classes = { "reason" } };
}
