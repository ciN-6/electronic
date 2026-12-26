using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Mods;
using Electronic.Tests;

namespace Electronic.App.Tests;

/// <summary>
/// The window with the mods the program ships, and a small build made with the gestures. With ELECTRONIC_CAPTURE_DIR set,
/// its picture is saved there.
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
            ["breadboard", "clock-module", "clock-module", "led", "power-module", "push-button", "resistor-1k", "resistor-220", "w65c02s", "wire"],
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
            ui.Take("led");
            ui.Drag(Hole($"d{at + 5}"), Hole($"d{at + 7}"));
            ui.Drag(Hole($"a{at + 7}"), Hole($"tn{at + 7}"));
        }

        ui.Move(Hole("h40"));
        ui.Settle();

        Assert.Equal(
            ["breadboard", "resistor-220", "led", "resistor-1k", "led"], ui.Build.Parts.Select(part => part.PartId));
        Assert.Equal(4, ui.Build.Wires.Count);
        Assert.Empty(ui.Log);
        Assert.Null(ui.State.Hand.Part);
        Assert.Null(ui.State.Selection.Item);

        if (Environment.GetEnvironmentVariable("ELECTRONIC_CAPTURE_DIR") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            ui.Window.CaptureRenderedFrame()!.Save(Path.Combine(folder, "workbench.png"), new PngBitmapEncoderOptions());
        }
    }

    internal static (LoadedMods Mods, Playthrough Playthrough) Shipped()
    {
        var mods = ModLoader.Load(new(Path.Combine(ProgramFolder, "mods"), Path.Combine(ProgramFolder, "no-mods"))
        {
            Program = new HostRegistration(),
            PanelsContract = typeof(Electronic.Contract.Panels.IPanel).Assembly,
        });
        return (mods, Playthrough.From(mods));
    }

    private static string ProgramFolder
    {
        get
        {
            var configuration = typeof(CaptureTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Single(attribute => attribute.Key == "Configuration").Value!;
            return Path.Combine(RepositoryRoot.Path, "src", "Electronic.App", "bin", configuration, "net10.0");
        }
    }
}
