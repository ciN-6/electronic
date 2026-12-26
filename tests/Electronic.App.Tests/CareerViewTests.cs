using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Electronic.App.Workbenches;
using Electronic.Contract;
using Electronic.Contract.Panels;
using Electronic.Host;
using Electronic.Integration.Tests;

namespace Electronic.App.Tests;

/// <summary>
/// The Career in the window, with the mods the program ships: the player buys in the Shop, takes from the Inventory,
/// places and removes, all with the mouse.
/// </summary>
public sealed class CareerViewTests
{
    private const int TenHertz = 3;

    // What the parts are, for the places of their pins and holes.
    private static readonly Lazy<Playthrough> Shipped = new(() => CaptureTests.Shipped().Playthrough);

    [AvaloniaFact]
    public void A_new_Career_has_money_a_Shop_and_an_empty_Inventory_in_place_of_the_Parts_list()
    {
        using var player = new CareerPlayer();

        Assert.False(player.Ui.Find<Border>("PartsPanel").IsVisible);
        Assert.True(player.Sees("tab-inventory"));
        Assert.True(player.Sees("tab-shop"));
        Assert.StartsWith("Nothing in the Inventory", player.Text("nothing"));
        Assert.False(player.Sees("search"));

        player.Show("shop");

        Assert.Equal("$31.00", player.Text("money"));
        Assert.Equal("$0.20", player.Text("price-led-standard"));
        // A line for each offer of the trial tech.
        Assert.Equal(9, player.Lines.Count);
        Assert.Contains("offer-clock-module-slow", player.Lines);
    }

    [AvaloniaFact]
    public void Buying_a_quantity_takes_its_price_and_fills_the_Inventory()
    {
        using var player = new CareerPlayer();

        player.Buy("led-standard", 3);

        Assert.Equal("$30.40", player.Text("money"));
        player.Show("inventory");
        Assert.Equal(["stock-led-standard"], player.Lines);
        Assert.Equal("×3", player.Text("count-led-standard"));
    }

    [AvaloniaFact]
    public void A_quantity_typed_is_what_is_bought_and_the_Career_refuses_one_too_large()
    {
        using var player = new CareerPlayer();

        player.TypeQuantity("led-standard", "3");
        player.Press("buy-led-standard");
        Assert.Equal("$30.40", player.Text("money"));

        player.TypeQuantity("led-standard", "500");
        player.Press("buy-led-standard");

        Assert.Equal("$30.40", player.Text("money"));
        Assert.Equal("The quantity goes from 1 to 100.", player.Text("RefusalText"));
    }

    [AvaloniaTheory]
    [InlineData("2.5")]
    [InlineData("12x")]
    [InlineData("")]
    public void What_is_typed_and_is_no_whole_number_buys_nothing_and_the_field_is_put_right(string typed)
    {
        using var player = new CareerPlayer();

        player.TypeQuantity("led-standard", typed);
        player.Press("buy-led-standard");

        Assert.Equal("$31.00", player.Text("money"));
        var field = player.Look<NumericUpDown>("quantity-led-standard")!;
        Assert.True(int.TryParse(field.Text, out var shown), $"'{field.Text}' left in the field");
        Assert.Equal(shown, field.Value);
    }

    [AvaloniaFact]
    public void Money_goes_below_zero_and_a_better_grade_of_equipment_then_says_why_it_is_not_sold()
    {
        using var player = new CareerPlayer(data => data.FasterClock());
        player.Show("shop");
        // One at a time: no quantity to choose.
        Assert.False(player.Sees("quantity-clock-module-fast"));

        player.Buy("w65c02s-standard", 10);

        Assert.StartsWith("-$", player.Text("money"));
        Assert.Equal(
            Colour(PaletteRoles.TroubleText), ((ISolidColorBrush)player.Look<TextBlock>("money")!.Foreground!).Color);

        var money = player.Text("money");
        player.Press("buy-clock-module-fast");

        Assert.Equal(
            "Clock module: a better grade of equipment is only bought out of a positive balance.", player.Text("RefusalText"));
        Assert.Equal(money, player.Text("money"));
    }

    [AvaloniaFact]
    public void A_click_takes_a_copy_in_hand_and_placed_then_removed_it_comes_back()
    {
        using var player = new CareerPlayer();
        var ui = player.Ui;
        player.Buy("breadboard-standard", 1);
        player.Show("inventory");

        player.Press("stock-breadboard-standard");

        Assert.Equal("breadboard", ui.State.Hand.Part!.Id);
        Assert.Contains("in-hand", player.Look<Border>("stock-breadboard-standard")!.Classes);
        // Still counted while in hand.
        Assert.Equal("×1", player.Text("count-breadboard-standard"));

        player.Press("stock-breadboard-standard");
        Assert.Null(ui.State.Hand.Part);
        Assert.DoesNotContain("in-hand", player.Look<Border>("stock-breadboard-standard")!.Classes);

        player.Press("stock-breadboard-standard");
        ui.Click(new PaintPoint(3200, 2000));
        ui.Settle();

        Assert.Equal(["breadboard"], ui.Build.Parts.Select(part => part.PartId));
        Assert.Empty(player.Lines);

        ui.Click(new PaintPoint(3200, 2000));
        ui.Key(PhysicalKey.Delete);
        ui.Settle();

        Assert.Empty(ui.Build.Parts);
        Assert.Equal("×1", player.Text("count-breadboard-standard"));
    }

    [AvaloniaFact]
    public void A_copy_dragged_from_the_Inventory_is_placed_and_a_right_click_puts_back_one_held()
    {
        using var player = new CareerPlayer();
        var ui = player.Ui;
        player.Buy("breadboard-standard", 2);
        player.Show("inventory");

        ui.Drag(player.Middle("stock-breadboard-standard"), ui.OnScreen(new(3200, 2000)));
        ui.Settle();

        Assert.Equal(["breadboard"], ui.Build.Parts.Select(part => part.PartId));
        Assert.Null(ui.State.Hand.Part);
        Assert.Equal("×1", player.Text("count-breadboard-standard"));

        player.Press("stock-breadboard-standard");
        ui.Click(player.Middle("stock-breadboard-standard"), MouseButton.Right);
        ui.Settle();

        Assert.Null(ui.State.Hand.Part);
    }

    [AvaloniaFact]
    public void A_burnt_out_LED_is_lost_when_removed()
    {
        using var player = new CareerPlayer();
        var ui = player.Ui;
        foreach (var bought in new[] { "breadboard", "power-module", "led" })
            player.Buy($"{bought}-standard", 1);
        player.Buy("wire-standard", 4);
        player.Show("inventory");
        player.Place(new("board", new("breadboard", "standard"), [], NopBuild.BoardAt));
        player.Place(new("power", new("power-module", "standard"), [], new(400, 1300)));
        // Straight across the supply, with no resistor.
        player.Place(new("led", new("led", "standard"), ["c5", "c8"], NopBuild.BoardAt));
        var power = ui.State.Layout.Part(2)!;
        ui.Drag(power.Pins[0], Hole("tp1"));
        ui.Drag(power.Pins[1], Hole("tn1"));
        ui.Drag(Hole("tp5"), Hole("a5"));
        ui.Drag(Hole("a8"), Hole("tn8"));
        ui.Settle();

        player.Press("PowerSwitch");
        ui.Wait(1);
        player.Press("PowerSwitch");
        ui.Click(ui.State.Layout.Part(3)!.Bounds.Centre);
        ui.Key(PhysicalKey.Delete);
        ui.Settle();

        Assert.Equal(["breadboard", "power-module"], ui.Build.Parts.Select(part => part.PartId));
        Assert.DoesNotContain("stock-led-standard", player.Lines);

        // An intact one, removed, comes back.
        ui.Click(ui.State.Layout.Wires[0].Curve.Samples[ui.State.Layout.Wires[0].Curve.Samples.Count / 2]);
        ui.Key(PhysicalKey.Delete);
        ui.Settle();

        Assert.Equal("×1", player.Text("count-wire-standard"));
    }

    [AvaloniaFact]
    public void The_search_filters_each_list_by_name_and_says_when_nothing_matches()
    {
        using var player = new CareerPlayer();
        player.Show("shop");
        var field = player.Look<TextBox>("search")!;
        Assert.Equal("Search", field.PlaceholderText);
        Assert.False(field.IsFocused);

        player.Type("search", "220 res");

        Assert.Equal(["offer-resistor-220-standard"], player.Lines);

        player.Press("search-clear");
        player.Type("search", " zzz ");
        Assert.Empty(player.Lines);
        Assert.Equal("Nothing for sale matches \"zzz\".", player.Text("nothing"));

        player.Press("search-clear");
        Assert.Equal(9, player.Lines.Count);
        Assert.False(player.Sees("nothing"));

        // Its text stays while the panel is hidden, and the Inventory has its own.
        player.Type("search", "led");
        player.Buy("led-standard", 1);
        player.Show("inventory");
        Assert.Equal("", player.Look<TextBox>("search")!.Text ?? "");
        player.Show("shop");
        Assert.Equal("led", player.Look<TextBox>("search")!.Text);

        player.Press("search");
        player.Ui.Key(PhysicalKey.Escape);
        Assert.Equal("", player.Look<TextBox>("search")!.Text);
    }

    [AvaloniaFact]
    public void A_part_taken_in_hand_takes_the_keys_from_the_search_field()
    {
        using var player = new CareerPlayer();
        player.Buy("led-standard", 1);
        player.Show("inventory");
        player.Type("search", "led");

        player.Press("stock-led-standard");
        player.Ui.Key(PhysicalKey.Escape);
        player.Ui.Settle();

        Assert.Null(player.Ui.State.Hand.Part);
        Assert.Equal("led", player.Look<TextBox>("search")!.Text);
    }

    [AvaloniaFact]
    public void The_money_and_the_search_field_stay_in_sight_while_the_lines_scroll()
    {
        using var player = new CareerPlayer();
        player.Run.Window.Height = 420;
        player.Ui.Settle();
        player.Show("shop");
        var list = player.Look<ScrollViewer>("list")!;
        var money = player.Middle("money");
        var field = player.Middle("search");
        Assert.True(list.Extent.Height > list.Viewport.Height, $"{list.Extent} in {list.Viewport}");

        player.Ui.Input(window => window.MouseWheel(player.Middle("list"), new(0, -20)));
        player.Ui.Settle();

        Assert.True(list.Offset.Y > 0);
        Assert.True(player.Sees("money"));
        Assert.Equal(money, player.Middle("money"));
        Assert.Equal(field, player.Middle("search"));
    }

    [AvaloniaFact]
    public void Left_and_reopened_the_Career_has_its_money_its_Inventory_and_its_panels_where_they_were()
    {
        using var player = new CareerPlayer();
        player.Buy("led-standard", 3);
        player.Buy("breadboard-standard", 1);
        player.Show("inventory");
        player.Place(new("board", new("breadboard", "standard"), [], NopBuild.BoardAt));
        player.Show("shop");
        player.Ui.DragTo(player.Middle("tab-shop"), player.Middle("tab-inventory"));
        var zone = player.Middle("zone-left-end");
        player.Ui.Input(window => window.MouseMove(zone, RawInputModifiers.LeftMouseButton));
        player.Ui.Up(zone);
        player.Ui.Settle();
        var money = player.Text("money");
        var shopAt = player.Middle("money");

        player.Reopen();

        Assert.Equal(money, player.Text("money"));
        Assert.Equal(shopAt, player.Middle("money"));
        Assert.Equal("×3", player.Text("count-led-standard"));
        Assert.Equal(["breadboard"], player.Ui.Build.Parts.Select(part => part.PartId));
    }

    [AvaloniaFact]
    public void The_NOP_build_bought_and_placed_from_the_Inventory_counts()
    {
        using var player = new CareerPlayer();
        var ui = player.Ui;
        var clock = new PartCopy("clock-module", "slow");
        var steps = NopBuild.Parts(clock);
        foreach (var bought in steps.GroupBy(step => step.Copy))
            player.Buy($"{bought.Key.PartId}-{bought.Key.Grade}", bought.Count() + (bought.Key.PartId == "led" ? 2 : 0));
        player.Buy("wire-standard", NopBuild.Wires().Count + 5);

        player.Show("inventory");
        foreach (var step in steps)
            player.Place(step);
        foreach (var wire in NopBuild.Wires())
        {
            ui.Drag(
                NopViewTests.End(ui, Shipped.Value, steps, wire.From), NopViewTests.End(ui, Shipped.Value, steps, wire.To));
        }

        ui.Settle();
        Assert.Equal(["stock-led-standard", "stock-wire-standard"], player.Lines);
        Assert.Equal("×2", player.Text("count-led-standard"));
        Assert.Equal("×5", player.Text("count-wire-standard"));

        var module = Shipped.Value.Parts.Single(part => part.Id == "clock-module");
        for (var position = 0; position < TenHertz; position++)
        {
            ui.Click(NopViewTests.Origin(Shipped.Value, steps.Single(step => step.Name == "clock"))
                + module.Controls[0].Bounds.Centre);
            ui.Settle();
        }

        // Both panels in sight, one above the other.
        ui.DragTo(player.Middle("tab-shop"), player.Middle("tab-inventory"));
        var zone = player.Middle("zone-left-end");
        ui.Input(window => window.MouseMove(zone, RawInputModifiers.LeftMouseButton));
        ui.Up(zone);
        ui.Settle();
        player.Press("PowerSwitch");

        var shown = new List<int>();
        for (var frame = 0; frame < 60; frame++)
        {
            ui.Frame();
            if (Count() is { } count && (shown.Count == 0 || shown[^1] != count))
                shown.Add(count);
        }

        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, 0], shown.SkipWhile(count => count != 0).Take(9));

        while (Count() != 5)
            ui.Frame();
        ui.Frame();
        CaptureTests.Capture(ui.Window, "70-career.png");

        int? Count() => ui.Logic.Seen!.Run is { } run
            ? NopBuild.Leds.Select((led, bit) => run.Elements[NopBuild.IdOf(steps, led)][0].Brightness > 0.5 ? 1 << bit : 0).Sum()
            : null;
    }

    [AvaloniaFact]
    public void A_Sandbox_has_no_money_and_no_Shop_and_the_Parts_list_shows_everything()
    {
        using var data = new PlayerData();
        using var run = new Run(data);
        run.NewPlaythrough("Free");
        var ui = run.Ui;
        ui.Settle();

        Assert.True(ui.Find<Border>("PartsPanel").IsVisible);
        Assert.Equal(10, ui.Find<ItemsControl>("PartsList").Items.Count);
        Assert.False(ui.Find<Avalonia.Controls.Menu>("ViewMenu").IsVisible);
        Assert.DoesNotContain(
            run.Window.GetVisualDescendants().OfType<Control>(),
            control => control.IsEffectivelyVisible && control.Name is "money" or "tab-shop" or "tab-inventory");

        ui.Take("breadboard");
        ui.Click(new PaintPoint(3200, 2000));
        ui.Settle();
        CaptureTests.Capture(ui.Window, "70-sandbox.png");
    }

    private static Color Colour(string role) =>
        ((ISolidColorBrush)Application.Current!.Resources[role]!).Color;

    private static PaintPoint Hole(string name) => NopViewTests.Hole(Shipped.Value, name);

    /// <summary>A player in a new Career.</summary>
    private sealed class CareerPlayer : IDisposable
    {
        private readonly PlayerData _data = new();

        public CareerPlayer(Action<PlayerData>? mods = null)
        {
            mods?.Invoke(_data);
            Run = new(_data);
            Run.NewPlaythrough("Career", mods is null ? ["mode-career"] : ["mod-faster-clock", "mode-career"]);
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

        public void Reopen()
        {
            var id = Path.GetFileNameWithoutExtension(Directory.GetFiles(_data.Folders.Saves, "*.json").Single());
            Run.Leave();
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
}
