using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Electronic.Host;
using Electronic.Tests;

namespace Electronic.App.Tests;

/// <summary>The report of a start, on folders written for one test.</summary>
public sealed class StartupTests : IDisposable
{
    private readonly TemporaryFolder _folder = new("app-");

    public StartupTests()
    {
        var texts = AppTexts.File(Program);
        Directory.CreateDirectory(Path.GetDirectoryName(texts)!);
        File.Copy(AppTexts.File(AppContext.BaseDirectory), texts);
    }

    private string Program => Path.Combine(_folder.Path, "program");

    private string Data => Path.Combine(_folder.Path, "data");

    private AppFolders Folders => new(Program, Data);

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void The_folder_of_the_player_is_made_at_start()
    {
        Run();

        Assert.True(Directory.Exists(Path.Combine(Data, "mods")));
    }

    [Fact]
    public void The_report_lists_the_folders_and_the_mods_in_load_order()
    {
        Mod(Folders.ShippedMods, "zeta", "Zeta");
        Mod(Folders.PlayerMods, "alpha", "Alpha", """, "dependencies": { "zeta": "1.0.0" }""");

        var lines = Run();

        Assert.Equal(
            [
                $"Mods shipped with the program: {Folders.ShippedMods}",
                $"Your mods: {Folders.PlayerMods}",
                "",
                "Loaded, in load order:",
                "  zeta 1.0.0 — Zeta (shipped)",
                "  alpha 1.0.0 — Alpha (yours)",
                "",
                "No mod refused.",
            ],
            lines);
    }

    [Fact]
    public void A_refused_mod_stands_out_with_its_version_reason_and_file()
    {
        Mod(Folders.PlayerMods, "alpha", "Alpha", """, "dependencies": { "gone": "1.0.0" }""");
        Directory.CreateDirectory(Path.Combine(Folders.PlayerMods, "empty"));

        var lines = Run();

        Assert.Contains("No mod loaded.", lines);
        Assert.Contains("!! Mods refused, not loaded:", lines);
        var alpha = Assert.Single(lines, line => line.StartsWith("!!   alpha 1.0.0: ", StringComparison.Ordinal));
        Assert.Contains("Not installed: gone", alpha);
        Assert.EndsWith($"[file: {Path.Combine(Folders.PlayerMods, "alpha", "mod.json")}]", alpha);
        var empty = Assert.Single(lines, line => line.StartsWith("!!   empty: ", StringComparison.Ordinal));
        Assert.Contains("mod.json", empty);
    }

    [Fact]
    public void The_texts_of_the_mods_override_those_of_the_program()
    {
        Mod(Folders.PlayerMods, "alpha", "Alpha");
        Write(Path.Combine(Folders.PlayerMods, "alpha", "lang", "en.json"), """{ "report.yours": "de toi" }""");

        Assert.Contains("  alpha 1.0.0 — Alpha (de toi)", Run());
    }

    [Fact]
    public void What_the_loader_logged_comes_last()
    {
        Mod(Folders.PlayerMods, "alpha", "Alpha");
        Directory.CreateDirectory(Path.Combine(Folders.PlayerMods, "alpha", "stray"));

        var lines = Run();

        var heading = Array.IndexOf(lines, "Notes from loading:");
        Assert.True(heading > Array.IndexOf(lines, "No mod refused."));
        Assert.Contains("stray", lines[heading + 1]);
    }

    [Fact]
    public void The_log_file_holds_what_the_console_says_and_is_replaced()
    {
        Write(Folders.LogFile, "of an earlier start");

        var lines = Run();

        Assert.Equal(lines, File.ReadAllLines(Folders.LogFile));
    }

    [Fact]
    public void A_log_file_that_cannot_be_written_is_said_and_the_start_goes_on()
    {
        // A folder where the file goes: no system writes a file there.
        Directory.CreateDirectory(Folders.LogFile);

        var lines = Run();

        Assert.Contains("No mod refused.", lines);
        Assert.StartsWith($"The report could not be written to {Folders.LogFile}: ", lines[^1]);
    }

    [Fact]
    public void A_data_folder_that_cannot_be_made_is_said_and_the_start_goes_on()
    {
        Write(Data, "a file where the folder goes");

        var lines = Run();

        Assert.Contains(lines, line => line.StartsWith("Your mods folder could not be made: ", StringComparison.Ordinal));
        Assert.Contains("No mod refused.", lines);
    }

    [AvaloniaFact]
    public void With_an_empty_mods_folder_the_program_opens_a_window_on_an_empty_workbench()
    {
        Directory.CreateDirectory(Folders.ShippedMods);
        var loaded = Startup.Run(Folders, TextWriter.Null);

        var ui = new Ui(Playthrough.From(loaded.Mods), loaded.Formatter);

        Assert.True(ui.Window.IsVisible);
        Assert.Empty(ui.Build.Parts);
        Assert.Empty(ui.Build.Wires);
        Assert.Equal(0, ui.Find<ItemsControl>("PartsList").ItemCount);
    }

    private string[] Run()
    {
        var output = new StringWriter();
        Startup.Run(Folders, output);
        var reader = new StringReader(output.ToString());
        List<string> lines = [];
        while (reader.ReadLine() is { } line)
            lines.Add(line);

        return [.. lines];
    }

    private static void Mod(string folder, string id, string name, string more = "") => Write(
        Path.Combine(folder, id, "mod.json"),
        $$"""{ "id": "{{id}}", "name": "{{name}}", "version": "1.0.0", "host": "0.1.0"{{more}} }""");

    private static void Write(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }
}
