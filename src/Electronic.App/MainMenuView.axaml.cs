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

    // Null until the page of a new playthrough is first asked for.
    private NewPlaythroughChoices? _choices;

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
