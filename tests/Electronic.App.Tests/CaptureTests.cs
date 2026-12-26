using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Mods;
using Electronic.Host.Saves;
using Electronic.Tests;

namespace Electronic.App.Tests;

/// <summary>
/// The window with the mods the program ships: a small build made with the gestures, then the main menu. With
/// ELECTRONIC_CAPTURE_DIR set, their pictures are saved there.
/// </summary>
public sealed class CaptureTests
{
    [AvaloniaFact]
    public void Core_and_sandbox_give_the_Sandbox_mode_and_every_part_of_core_in_the_list()
    {
        var (mods, playthrough) = Shipped();
        var ui = new Ui(playthrough, mods.Texts["en"]);

        Assert.Equal("Sandbox.SandboxMode", playthrough.Mode.GetType().FullName);
        // A line for each grade: the clock module has two.
        Assert.Equal(
            ["breadboard", "clock-module", "clock-module", "led-red", "power-module", "push-button", "resistor-1k", "resistor-220", "w65c02s", "wire"],
            ui.Find<ItemsControl>("PartsList").Items.Cast<PartLine>()
                .Select(line => line.Choice.Part.Id).Order(StringComparer.Ordinal));
    }

    [AvaloniaFact]
    public void The_shipped_mods_give_a_window_where_a_small_build_is_wired()
    {
        var (mods, playthrough) = Shipped();
        var ui = new Ui(playthrough, mods.Texts["en"]);
        var board = playthrough.Parts.Single(part => part.Id == "breadboard");
        PaintPoint Hole(string name)
        {
            var hole = board.FindHole(name)!;
            return new(100 + hole.X, 1500 + hole.Y);
        }

        ui.Take("breadboard");
        ui.Click(new PaintPoint(3200, 1500 + 850));
        ui.Settle();
        // Closer, the whole board still in sight.
        ui.Input(window => window.MouseWheel(ui.OnScreen(new(0, 1500)), new(0, 2)));

        // Two rows from the plus rail to the minus rail, each through a resistor and an LED.
        foreach (var (resistor, at) in new[] { ("resistor-220", 5), ("resistor-1k", 20) })
        {
            ui.Drag(Hole($"tp{at}"), Hole($"a{at}"));
            ui.Take(resistor);
            ui.Drag(Hole($"c{at}"), Hole($"c{at + 5}"));
            ui.Take("led-red");
            ui.Drag(Hole($"d{at + 5}"), Hole($"d{at + 7}"));
            ui.Drag(Hole($"a{at + 7}"), Hole($"tn{at + 7}"));
        }

        ui.Move(Hole("h40"));
        ui.Settle();

        Assert.Equal(
            ["breadboard", "resistor-220", "led-red", "resistor-1k", "led-red"], ui.Build.Parts.Select(part => part.PartId));
        Assert.Equal(4, ui.Build.Wires.Count);
        Assert.Empty(ui.Log);
        Assert.Null(ui.State.Hand.Part);
        Assert.Null(ui.State.Selection.Item);

        Capture(ui.Window, "workbench.png");
    }

    [AvaloniaFact]
    public void The_Net_trace_lights_a_Net_of_the_shipped_parts_and_names_its_pins()
    {
        var (mods, playthrough) = Shipped();
        var ui = new Ui(playthrough, mods.Texts["en"]);
        var board = playthrough.Parts.Single(part => part.Id == "breadboard");
        PaintPoint Hole(string name)
        {
            var hole = board.FindHole(name)!;
            return new(100 + hole.X, 1500 + hole.Y);
        }

        ui.Take("breadboard");
        ui.Click(new PaintPoint(3200, 1500 + 850));
        ui.Settle();
        ui.Take("w65c02s");
        ui.Click(Hole("f10") + new PaintPoint(950, -300));
        ui.Settle();
        // The first address line to an LED through its resistor, and on to the minus rail.
        ui.Drag(Hole("j18"), Hole("a35"));
        ui.Take("resistor-220");
        ui.Drag(Hole("c35"), Hole("c40"));
        ui.Take("led-red");
        ui.Drag(Hole("d40"), Hole("d42"));
        ui.Drag(Hole("a42"), Hole("tn42"));
        ui.Input(window => window.MouseWheel(ui.OnScreen(Hole("f20")), new(0, 4)));

        ui.Move(ui.OnScreen(Hole("h18")), RawInputModifiers.Alt);
        ui.Settle();

        var trace = ui.Effects.Trace;
        Assert.Equal(["", "A0"], trace.Pins.Select(pin => pin.Name).Order(StringComparer.Ordinal));
        Assert.Single(trace.Wires);
        Assert.Equal(10, trace.Holes.Count);
        Assert.Empty(ui.Log);

        Capture(ui.Window, "net-trace.png");
    }

    [AvaloniaFact]
    public void The_main_menu_and_its_pages_show_the_mods_and_the_saved_games()
    {
        using var folders = new MenuFolders();
        folders.Player("trial", "Trial career", modes: [("career", "Career")]);
        folders.Player("cheap-parts", "Cheap parts", more: """, "dependencies": { "more-techs": "1.0.0" }""");
        folders.Save("NOP counter", new("sandbox", "sandbox"));
        var renamed = folders.Save("First LED", new("career", "trial"));
        folders.Write("data/saves/playthrough-7.json", """{ "format": 99, "program": "0.4.0" }""");
        folders.Write("data/saves/playthrough-8.json", "{");
        var catalog = ModCatalog.Read(new(Path.Combine(ProgramFolder, "mods"), folders.Folders.PlayerMods)
        {
            Program = new AppRegistration(),
            PanelsContract = typeof(Electronic.Contract.Panels.IPanel).Assembly,
        });
        var menu = new Menu(folders, catalog: catalog);
        Capture(menu.Window, "main-menu.png");

        menu.Click("new-game");
        menu.Click("mod-trial");
        menu.Key(PhysicalKey.ArrowDown);
        Assert.Contains("mode-career", menu.Rows);
        Capture(menu.Window, "new-game.png");

        menu.Click("back");
        menu.Click("saved-games");
        Assert.Contains("save-" + renamed, menu.Rows);
        Capture(menu.Window, "saved-games.png");

        menu.Click("rename-" + renamed);
        Capture(menu.Window, "rename.png");

        menu.Key(PhysicalKey.Escape);
        menu.Key(PhysicalKey.Escape);
        menu.Click("mods");
        Capture(menu.Window, "mods.png");
    }

    internal static void Capture(TopLevel window, string file)
    {
        if (Environment.GetEnvironmentVariable("ELECTRONIC_CAPTURE_DIR") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            window.CaptureRenderedFrame()!.Save(Path.Combine(folder, file), new PngBitmapEncoderOptions());
        }
    }

    internal static (LoadedMods Mods, Playthrough Playthrough) Shipped()
    {
        var mods = ModLoader.Load(new(Path.Combine(ProgramFolder, "mods"), Path.Combine(ProgramFolder, "no-mods"))
        {
            Program = new AppRegistration(),
            PanelsContract = typeof(Electronic.Contract.Panels.IPanel).Assembly,
        });
        // The Sandbox, chosen as the menu does: the Career comes first.
        var empty = new PlaythroughSave(
            "0.0.0", "Capture", default, new("sandbox", "sandbox"), [], [],
            [new(SavedWorkbench.MainId, null, 1, [], [])], new Dictionary<string, SavedState>());
        return (mods, Playthrough.Start(mods, empty).Playthrough!);
    }

    internal static string ProgramFolder
    {
        get
        {
            var configuration = typeof(CaptureTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Single(attribute => attribute.Key == "Configuration").Value!;
            return Path.Combine(RepositoryRoot.Path, "src", "Electronic.App", "bin", configuration, "net10.0");
        }
    }
}
