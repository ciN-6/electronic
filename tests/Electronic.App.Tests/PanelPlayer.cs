using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Electronic.Host.Saves;
using Electronic.Tests;

namespace Electronic.App.Tests;

/// <summary>
/// A player with the test mod of panels, as the build installs it beside the tests, and what they do with it in a
/// playthrough of the shipped mods.
/// </summary>
internal sealed class PanelPlayer : IDisposable
{
    private readonly PlayerData _data = new();

    public PanelPlayer()
    {
        var installed = Path.Combine(AppContext.BaseDirectory, "mods", "test-panels");
        var folder = Path.Combine(_data.Folders.PlayerMods, "test-panels");
        foreach (var file in Directory.EnumerateFiles(installed, "*", SearchOption.AllDirectories))
        {
            var to = Path.Combine(folder, Path.GetRelativePath(installed, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to);
        }

        Run = new(_data);
        Run.NewPlaythrough("Panels", "mod-test-panels");
        Run.Ui.Settle();
    }

    public Run Run { get; private set; }

    public Ui Ui => Run.Ui;

    public PlayerData Data => _data;

    /// <summary>The arrangement in the file, read while the playthrough is closed.</summary>
    public DesktopLayout SavedLayout()
    {
        var saves = new SaveFolder(_data.Folders.Saves, new HandClock());
        Assert.Null(saves.Open(Id, out var opened));
        using (opened)
            return opened!.Save.Layout!;
    }

    public string Id => Path.GetFileNameWithoutExtension(Directory.GetFiles(_data.Folders.Saves, "*.json").Single());

    public byte[] SaveFile => _data.File(Id);

    public void Dispose()
    {
        Run.Dispose();
        _data.Dispose();
    }

    /// <summary>Leaves for the main menu and opens the playthrough again.</summary>
    public void Reopen()
    {
        Run.Leave();
        Run.OpenSaved(Id);
        Ui.Settle();
    }

    public T? Look<T>(string name)
        where T : Control =>
        Run.Window.GetVisualDescendants().OfType<T>()
            .SingleOrDefault(control => control.Name == name && control.IsEffectivelyVisible);

    public bool Sees(string name) => Look<Control>(name) is not null;

    public string Text(string name) => Look<TextBlock>(name)!.Text!;

    public Point Middle(string name)
    {
        var control = Look<Control>(name);
        Assert.True(control is not null, $"{name} is not on screen");
        control.BringIntoView();
        Ui.Frame();
        return control.TranslatePoint(new(control.Bounds.Width / 2, control.Bounds.Height / 2), Run.Window)!.Value;
    }

    public void Press(string name)
    {
        Ui.Click(Middle(name));
        Ui.Settle();
    }
}
