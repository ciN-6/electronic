using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Electronic.Host;
using Electronic.Host.Mods;
using Electronic.Host.Saves;
using Electronic.Tests;

namespace Electronic.App.Tests;

/// <summary>The mods and playthroughs of one test, on disk.</summary>
internal sealed class MenuFolders : IDisposable
{
    public static readonly DateTimeOffset Now = new(2026, 12, 26, 14, 30, 0, TimeSpan.Zero);

    private readonly TemporaryFolder _folder = new("menu-");

    public AppFolders Folders => new(At("program"), At("data"));

    public SaveFolder Saves => new(Folders.Saves, new FixedTime(Now));

    public ModCatalog Catalog => ModCatalog.Read(new(Folders.ShippedMods, Folders.PlayerMods)
    {
        Program = new HostRegistration(),
    });

    public void Dispose() => _folder.Dispose();

    public void Shipped(string id, string name, string more = "", (string Id, string Name)[]? modes = null) =>
        Mod("program", id, name, more, modes ?? []);

    public void Player(string id, string name, string more = "", (string Id, string Name)[]? modes = null) =>
        Mod("data", id, name, more, modes ?? []);

    public string Save(string name, SavedMode? mode = null)
    {
        var refusal = Saves.Create(
            new("0.1.0", name, default, mode, [], [], [new(SavedWorkbench.MainId, null, 1, [], [])],
                new Dictionary<string, SavedState>()),
            out var id);
        Assert.Null(refusal);
        return id!;
    }

    /// <summary>Keeps a playthrough open, as another program would.</summary>
    public IDisposable Hold(string id)
    {
        Assert.Null(Saves.Open(id, out var open));
        return open!;
    }

    public void Write(string file, string text)
    {
        var path = At(file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private string At(string path) => Path.Combine(_folder.Path, path);

    private void Mod(string under, string id, string name, string more, (string Id, string Name)[] modes)
    {
        var folder = $"{under}/mods/{id}";
        Write($"{folder}/mod.json", $$"""{ "id": "{{id}}", "name": "{{name}}", "version": "1.0.0", "host": "0.1.0"{{more}} }""");
        foreach (var mode in modes)
            Write($"{folder}/modes/{mode.Id}.json", """{ "class": "Test.Mode" }""");
        if (modes.Length > 0)
            Write($"{folder}/lang/en.json", "{" + string.Join(",", modes.Select(m => $"\"mode.{m.Id}\": \"{m.Name}\"")) + "}");
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

/// <summary>The window showing the main menu, and what the menu asked for.</summary>
internal sealed class Menu
{
    public Menu(MenuFolders folders, ModCatalog? catalog = null)
    {
        var formatter = new MessageFormatter(AppTexts.Read(AppTexts.File(AppContext.BaseDirectory)));
        Window = new(formatter);
        View = new(
            catalog ?? folders.Catalog, folders.Saves, formatter, Opened.Add,
            (name, mods, mode) => Started = (name, mods, mode), () => Quits++);
        Window.ShowScreen(View);
        Window.Show();
        Render();
    }

    public MainWindow Window { get; }

    public MainMenuView View { get; }

    public List<string> Opened { get; } = [];

    public (string Name, IReadOnlySet<string> Mods, string? Mode)? Started { get; private set; }

    public int Quits { get; private set; }

    public string? Heading => Find<TextBlock>("Heading").Text;

    /// <summary>The names of what can be chosen on the page.</summary>
    public string[] Rows => [.. Window.GetVisualDescendants().OfType<Button>()
        .Where(button => button.IsEffectivelyVisible && button.Classes.Contains("menu-row"))
        .Select(button => button.Name!)];

    /// <summary>The name of what the arrows are on.</summary>
    public string? Selected => View.GetVisualDescendants().OfType<Control>()
        .Single(control => control.Classes.Contains("selected")).Name;

    /// <summary>All the text the page shows.</summary>
    public string Said => Texts(View);

    public string TextOf(string name) => Texts(Find<Control>(name));

    public bool Ticked(string name) => Find<Control>(name).Classes.Contains("ticked");

    public T Find<T>(string name)
        where T : Control =>
        Window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    public void Key(PhysicalKey key) => Input(() =>
    {
        Window.KeyPressQwerty(key, RawInputModifiers.None);
        Window.KeyReleaseQwerty(key, RawInputModifiers.None);
    });

    /// <summary>Types over what is selected in the focused text box.</summary>
    public void Type(string text) => Input(() => Window.KeyTextInput(text));

    public void Hover(string name) => Input(() => Window.MouseMove(Middle(name)));

    public void Click(string name) => Input(() =>
    {
        var at = Middle(name);
        Window.MouseMove(at);
        Window.MouseDown(at, MouseButton.Left);
        Window.MouseUp(at, MouseButton.Left);
    });

    private Point Middle(string name)
    {
        var control = Find<Control>(name);
        control.BringIntoView();
        Render();
        return control.TranslatePoint(new(control.Bounds.Width / 2, control.Bounds.Height / 2), Window)!.Value;
    }

    private static string Texts(Visual visual) => string.Join('\n', visual.GetSelfAndVisualDescendants()
        .OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text));

    private void Input(Action input)
    {
        input();
        Render();
    }

    private void Render()
    {
        Dispatcher.UIThread.RunJobs();
        Window.CaptureRenderedFrame();
    }
}
