using System.Globalization;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Electronic.Contract;
using Electronic.Host.Mods;
using Electronic.Host.Saves;

namespace Electronic.App;

// What each page holds, and what choosing it does.
internal sealed partial class MainMenuView
{
    private void MainPage()
    {
        AddRow(Body, "new-game", Say("menu.new-game"), NewPlaythrough);
        AddRow(Body, "saved-games", Say("menu.saved-games"), () => Show(Page.SavedPlaythroughs));
        AddRow(Body, "mods", Say("menu.mods"), () => Show(Page.Mods));
        AddRow(Body, "quit", Say("menu.quit"), _quit);
    }

    private void NewPlaythrough()
    {
        _choices = new(
            _catalog, _saves.List().Select(playthrough => playthrough.Name),
            number => _formatter.Format(new("menu.game-name", MessageArgument.Number("number", number))));
        Show(Page.NewPlaythrough);
    }

    private void NewPlaythroughPage()
    {
        var choices = _choices!;
        Body.Children.Add(Section(Say("menu.name")));
        var name = Box("name", choices.Name);
        name.TextChanged += (_, _) => choices.Name = name.Text ?? "";
        Body.Children.Add(name);
        _lines.Add([new(name, Start)]);

        Body.Children.Add(Section(Say("menu.mods")));
        if (_catalog.Mods.Count == 0)
            Body.Children.Add(Sentence(Say("menu.no-mod")));
        foreach (var mod in _catalog.Mods)
        {
            var row = AddRow(Body, "mod-" + mod.Id, ModLines(mod), () => Tick(mod.Id), mod.Refusal is null, Box());
            row.Classes.Set("ticked", mod.Refusal is null && choices.Ticked.Contains(mod.Id));
        }

        var modes = choices.Modes;
        if (modes.Count > 1)
        {
            Body.Children.Add(Section(Say("menu.game-mode")));
            var chosen = choices.Mode;
            foreach (var mode in modes)
            {
                var row = AddRow(Body, "mode-" + mode.Id, Text(mode.Name ?? mode.Id), () =>
                {
                    choices.Mode = mode.Id;
                    Show(Page.NewPlaythrough, "mode-" + mode.Id);
                }, mark: Box(radio: true));
                row.Classes.Set("ticked", mode.Id == chosen);
            }
        }

        AddRow(Footer, "start", Say("menu.start"), Start);
    }

    private void Tick(string id)
    {
        _choices!.Toggle(id);
        Show(Page.NewPlaythrough, "mod-" + id);
    }

    private void Start() => _start(
        _choices!.FinalName, _choices.Ticked.ToHashSet(StringComparer.Ordinal), _choices.Mode);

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
}
