using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Electronic.App.Workbenches;
using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Saves;
using Electronic.Host.Tests;
using Electronic.Tests;

namespace Electronic.App.Tests;

/// <summary>The data folder of one player, over the program as it is built, and the mods a test puts in it.</summary>
internal sealed class PlayerData : IDisposable
{
    private readonly TemporaryFolder _folder = new("player-");
    private readonly TestMods _mods = new();

    public AppFolders Folders => new(CaptureTests.ProgramFolder, _folder.Path);

    public SaveFolder Saves => new(Folders.Saves, new HandClock());

    public void Dispose()
    {
        _folder.Dispose();
        _mods.Dispose();
    }

    /// <summary>A mod with no code, which changes the price of parts of <c>core</c>.</summary>
    public void CheapParts(params string[] parts)
    {
        Mod("cheap-parts", "Cheap parts", """, "loadAfter": ["core"]""");
        foreach (var part in parts is [] ? ["led-red", "breadboard"] : parts)
            Write($"cheap-parts/parts/{part}.json", """{ "price": 2 }""");
    }

    /// <summary>A mod with one tech, which puts the faster grade of the clock module of <c>core</c> on sale.</summary>
    /// <param name="explanation">The explanation of its tech, if it brings one.</param>
    public void FasterClock(string? explanation = null)
    {
        if (explanation is not null)
            Write("faster-clock/lang/en/techs/faster.md", explanation);
        Mod("faster-clock", "Faster clock", """, "dependencies": { "core": "0.2.0" }""");
        Write("faster-clock/techs/faster.json", """{ "unlockedParts": { "clock-module": { "grade": "fast" } } }""");
    }

    /// <summary>A mod, <c>sold-out</c>, which puts the LED of <c>core</c> on sale only once the trial tech is completed.</summary>
    public void SoldOut()
    {
        Mod("sold-out", "Sold out", """, "dependencies": { "core": "0.2.0" }""");
        Write("sold-out/techs/hard-wired-nop.json", """{ "unlockedParts": { "led-red": { "sale": "completion" } } }""");
    }

    /// <summary>A mod whose parts and their names go with it: a small display, a board and a wire.</summary>
    public void Display()
    {
        Mod("display", "Display", "");
        Write("display/parts/lcd-8x1.json", """
            { "package": { "kind": "module", "pins": 8 }, "price": 1,
              "pins": ["VSS", "VDD", "RS", "E", "D4", "D5", "D6", "D7"] }
            """);
        Write("display/parts/mini-board.json", """
            { "package": { "kind": "board" }, "price": 1,
              "holes": { "main": { "rows": ["a", "b", "c", "d"], "columns": 8, "x": 0, "y": 0, "joined": "column" } } }
            """);
        Write("display/parts/ribbon.json", """{ "package": { "kind": "wire" }, "price": 0 }""");
        Write("display/lang/en.json", """{ "part.lcd-8x1": "LCD display, 8 characters", "part.mini-board": "Mini board", "part.ribbon": "Ribbon wire" }""");
    }

    /// <summary>A mod with a game mode, <c>strict</c>, which fails when told that the build changed.</summary>
    public void Strict()
    {
        Compiled("rules", "Rules", """
            public sealed class Mod : IModClass
            {
                public void Register(IModRegistry registry) { }
                public void Check(IModItems items) { }
            }

            public sealed class Mode : IGameMode
            {
                public AvailableParts Available => AvailableParts.NoLimit;
                public Message Exchange(CopyExchange exchange) => null;
                public void BuildChanged() => throw new InvalidOperationException("lost count");
                public void PowerChanged(bool on) { }
            }
            """);
        Write("rules/modes/strict.json", """{ "class": "Test.Mode" }""");
        Write("rules/lang/en.json", """{ "mode.strict": "Strict" }""");
    }

    /// <summary>A mod that writes <paramref name="marker"/> if any code of it runs, then fails.</summary>
    public void Intruder(string marker) => Compiled("intruder", "Intruder", $$"""
        public sealed class Mod : IModClass
        {
            static Mod()
            {
                System.IO.File.WriteAllText(@"{{marker}}", "ran");
                throw new InvalidOperationException("ran");
            }

            public void Register(IModRegistry registry) { }
            public void Check(IModItems items) { }
        }
        """);

    /// <summary>A mod, <c>reader</c>, whose panel shows one explanation in the right drawer, and nothing else.</summary>
    /// <param name="markdown">The text the mod brings as that document, if it brings it.</param>
    public void Reader(string document, string? markdown = null)
    {
        const string id = "reader";
        Mod(id, "Reader", $", \"panels\": \"0.3.0\", {TestMods.Code(id)}");
        _mods.Compile(id, id, $$"""
            namespace Test
            {
                using Avalonia.Controls;
                using Electronic.Contract.Panels;

                public sealed class Mod : IModClass
                {
                    public void Register(IModRegistry registry) => registry.Add(PanelPoints.Panels, "reader", new Panel());
                    public void Check(IModItems items) { }
                }

                public sealed class Panel : IPanel
                {
                    public string TitleKey => "reader.title";
                    public DrawerSide DefaultDrawer => DrawerSide.Right;
                    public bool IsAvailable(IPlaythroughState state) => true;
                    public Control CreateView(IPanelContext context) => context.Explanation("{{document}}");
                }
            }
            """,
            typeof(Electronic.Contract.Panels.IPanel).Assembly.Location,
            typeof(Avalonia.Controls.Control).Assembly.Location, typeof(Avalonia.AvaloniaObject).Assembly.Location);
        System.IO.File.Move(Path.Combine(_mods.Folder(id), id + ".dll"), Path.Combine(Folders.PlayerMods, id, id + ".dll"));
        Directory.Delete(_mods.Folder(id), recursive: true);
        Write($"{id}/lang/en.json", """{ "reader.title": "Reader" }""");
        if (markdown is not null)
            Write($"{id}/lang/en/{document}.md", markdown);
    }

    public void Remove(string mod) => Directory.Delete(Path.Combine(Folders.PlayerMods, mod), recursive: true);

    /// <summary>Copies a saved playthrough of another player.</summary>
    public void TakeSave(PlayerData from, string id)
    {
        Directory.CreateDirectory(Folders.Saves);
        System.IO.File.WriteAllBytes(Path.Combine(Folders.Saves, id + ".json"), from.File(id));
    }

    public byte[] File(string id) => System.IO.File.ReadAllBytes(Path.Combine(Folders.Saves, id + ".json"));

    public string Log => System.IO.File.ReadAllText(Folders.LogFile);

    private void Compiled(string id, string name, string source)
    {
        Mod(id, name, $", {TestMods.Code(id)}");
        _mods.Compile(id, id, "namespace Test\n{\n" + source + "\n}");
        System.IO.File.Move(Path.Combine(_mods.Folder(id), id + ".dll"), Path.Combine(Folders.PlayerMods, id, id + ".dll"));
        Directory.Delete(_mods.Folder(id), recursive: true);
    }

    private void Mod(string id, string name, string more) => Write(
        $"{id}/mod.json", $$"""{ "id": "{{id}}", "name": "{{name}}", "version": "1.0.0", "host": "0.1.0"{{more}} }""");

    private void Write(string file, string text)
    {
        var path = Path.Combine(Folders.PlayerMods, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllText(path, text);
    }
}

/// <summary>One start of the program over a data folder: its window, driven by the player, with a stepped logic.</summary>
internal sealed class Run : IDisposable
{
    private readonly HandClock _clock = new();
    private readonly List<SteppedLogic> _logics = [];

    public Run(PlayerData player, string? open = null, IReadOnlySet<string>? accepted = null)
    {
        var start = Startup.Begin(player.Folders, TextWriter.Null);
        var formatter = new MessageFormatter(start.Texts);
        var window = new MainWindow(formatter);
        Navigator = new(
            window, player.Folders, start, _clock,
            (playthrough, save) =>
            {
                _logics.Add(new(playthrough, _clock, save));
                return _logics[^1];
            },
            Restarts.Add, TextWriter.Null);
        Ui = new(window, _clock, () => _logics.LastOrDefault(), formatter);
        Navigator.Start(open, accepted);
        Ui.Frames(3);
    }

    public Navigator Navigator { get; }

    public Ui Ui { get; }

    public List<Restart> Restarts { get; } = [];

    public IReadOnlyList<SteppedLogic> Logics => _logics;

    public MainWindow Window => Ui.Window;

    public bool Closed => !Window.IsVisible;

    public bool InMenu => Shows<MainMenuView>();

    public bool Playing => Shows<PlaythroughView>();

    /// <summary>The message laid over the screen; null when there is none.</summary>
    public string? Message => Window.Modal.IsVisible ? Ui.Find<TextBlock>("MessageText").Text : null;

    public string Choice(string name) => (string)Ui.Find<Button>(name).Content!;

    public string Notice => Ui.Find<Border>("Notice").IsVisible ? Ui.Find<TextBlock>("NoticeText").Text! : "";

    public void Dispose()
    {
        Navigator.Dispose();
        Window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    public void Advance(TimeSpan time)
    {
        _clock.Advance(time);
        Ui.Settle();
    }

    public void Close()
    {
        Window.Close();
        Ui.Settle();
    }

    /// <summary>Clicks what the menu or a message offers.</summary>
    public void Press(string name)
    {
        Ui.Press(name);
        Ui.Settle();
    }

    /// <summary>
    /// A new playthrough, by the menu; <paramref name="ticks"/> are the rows clicked on its page. It is in the Sandbox
    /// unless a row chooses another mode, so that the parts are free to take.
    /// </summary>
    public void NewPlaythrough(string? name = null, params string[] ticks)
    {
        Press("new-game");
        if (name is not null)
            Ui.Find<TextBox>("name").Text = name;
        foreach (var row in ticks)
            Press(row);
        // The Career comes first, and hands out nothing that was not bought.
        if (!ticks.Any(row => row.StartsWith("mode-", StringComparison.Ordinal))
            && Window.GetVisualDescendants().OfType<Control>().Any(row => row.Name == "mode-sandbox"))
            Press("mode-sandbox");
        Press("start");
    }

    public void OpenSaved(string id)
    {
        Press("saved-games");
        Press("save-" + id);
    }

    public void Leave()
    {
        Press("MainMenu");
        Assert.True(InMenu);
    }

    private bool Shows<T>()
        where T : Control =>
        Window.GetVisualDescendants().OfType<T>().Any();
}

/// <summary>A board, two LEDs in it behind their resistors and two wires, placed with the gestures.</summary>
internal static class SmallBuild
{
    private const int BoardY = 1500;

    public static void Wire(Run run)
    {
        var ui = run.Ui;
        ui.Take("breadboard");
        ui.Click(new PaintPoint(3200, BoardY + 850));
        ui.Settle();
        foreach (var at in new[] { 5, 20 })
        {
            ui.Drag(Hole(run, $"tp{at}"), Hole(run, $"a{at}"));
            ui.Take("resistor-220");
            ui.Drag(Hole(run, $"c{at}"), Hole(run, $"c{at + 5}"));
            ui.Take("led-red");
            ui.Drag(Hole(run, $"d{at + 5}"), Hole(run, $"d{at + 7}"));
        }

        ui.Settle();
    }

    public static PaintPoint Hole(Run run, string name)
    {
        var board = run.Ui.Build.Parts.Single(part => part.PartId is "breadboard" or "mini-board");
        var hole = run.Ui.State.Layout.Holes.Single(each => each.HolderId == board.Id && each.Name == name);
        return hole.At;
    }

    /// <summary>What is on the workbench, in words that two logics say alike.</summary>
    public static IReadOnlyList<string> Describe(BuildState build) =>
    [
        .. build.Parts.Select(part =>
            $"{part.Id} {part.PartId} {part.Grade} {part.Position} {string.Join(' ', part.Pins)} {part.Ghost is not null}"),
        .. build.Wires.Select(wire => $"{wire.Id} {wire.PartId} {wire.From} {wire.To} {wire.Ghost is not null}"),
    ];
}
