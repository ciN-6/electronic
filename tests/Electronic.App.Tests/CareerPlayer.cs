using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Electronic.Host;
using Electronic.Integration.Tests;

namespace Electronic.App.Tests;

/// <summary>A player in a new Career.</summary>
internal sealed class CareerPlayer : IDisposable
{
    // What the parts are, for the places of their pins and holes.
    internal static readonly Lazy<Playthrough> Shipped = new(() => CaptureTests.Shipped().Playthrough);

    private readonly PlayerData _data = new();

    public CareerPlayer(Action<PlayerData>? mods = null, string mod = "faster-clock")
    {
        mods?.Invoke(_data);
        Run = new(_data);
        Run.NewPlaythrough("Career", mods is null ? ["mode-career"] : [$"mod-{mod}", "mode-career"]);
        Ui.Settle();
    }

    public Run Run { get; }

    public Ui Ui => Run.Ui;

    /// <summary>The lines the panel first on screen shows, by name.</summary>
    public IReadOnlyList<string> Lines =>
        [.. Look<StackPanel>("lines")!.Children.Select(line => line.Name!)];

    public void Dispose()
    {
        Run.Dispose();
        _data.Dispose();
    }

    /// <summary>Leaves the playthrough and opens it again.</summary>
    /// <param name="edit">What happens to its save file meanwhile.</param>
    public void Reopen(Func<string, string>? edit = null)
    {
        var file = Directory.GetFiles(_data.Folders.Saves, "*.json").Single();
        var id = Path.GetFileNameWithoutExtension(file);
        Run.Leave();
        if (edit is not null)
            File.WriteAllText(file, edit(File.ReadAllText(file)));
        Run.OpenSaved(id);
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

    /// <summary>Brings a panel of the drawers to the front, unless it is there.</summary>
    public void Show(string panel)
    {
        // A click on the tab shown would fold its drawer.
        if (!Sees($"panel-{panel}"))
            Press($"tab-{panel}");
    }

    public void Type(string field, string text)
    {
        Press(field);
        Ui.Input(window => window.KeyTextInput(text));
        Ui.Settle();
    }

    public void TypeQuantity(string offer, string text)
    {
        Show("shop");
        var box = Look<NumericUpDown>($"quantity-{offer}")!;
        var field = box.GetVisualDescendants().OfType<TextBox>().Single();
        Ui.Click(Middle(box.Name!) - new Vector(box.Bounds.Width / 4, 0));
        field.SelectAll();
        if (text.Length == 0)
            Ui.Key(PhysicalKey.Delete);
        else
            Ui.Input(window => window.KeyTextInput(text));
        Ui.Settle();
    }

    public void Buy(string offer, int quantity)
    {
        Show("shop");
        var box = Look<NumericUpDown>($"quantity-{offer}");
        Assert.True(box is not null, $"{offer} takes no quantity");
        box.Value = quantity;
        Press($"buy-{offer}");
    }

    /// <summary>Takes a copy from the Inventory and places it as the build says.</summary>
    public void Place(PartStep step) => NopViewTests.Place(
        Ui, Shipped.Value, step, Middle($"stock-{step.Copy.PartId}-{step.Copy.Grade}"));
}
