using System.Reflection;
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
    public void The_shipped_mods_give_a_window_where_a_small_build_is_wired()
    {
        var mods = ModLoader.Load(new(Path.Combine(ProgramFolder, "mods"), Path.Combine(ProgramFolder, "no-mods"))
        {
            Program = new HostRegistration(),
            PanelsContract = typeof(Electronic.Contract.Panels.IPanel).Assembly,
        });
        var playthrough = Playthrough.From(mods);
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

        ui.Take("resistor-220");
        ui.Drag(Hole("c6"), Hole("c11"));
        ui.Take("led");
        ui.Drag(Hole("d11"), Hole("d13"));
        ui.Drag(Hole("tp4"), Hole("a6"));
        ui.Drag(Hole("a13"), Hole("tn10"));
        ui.Drag(Hole("j4"), Hole("bp5"));
        ui.Settle();

        Assert.Equal(["breadboard", "resistor-220", "led"], ui.Build.Parts.Select(part => part.PartId));
        Assert.Equal(3, ui.Build.Wires.Count);
        Assert.Empty(ui.Log);

        // A part in hand over the board, with the holes it would go in.
        ui.Take("resistor-1k");
        ui.Click(Hole("h14"));
        ui.Move(Hole("h19"));
        ui.Settle();

        if (Environment.GetEnvironmentVariable("ELECTRONIC_CAPTURE_DIR") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            ui.Window.CaptureRenderedFrame()!.Save(Path.Combine(folder, "workbench.png"), new PngBitmapEncoderOptions());
        }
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
