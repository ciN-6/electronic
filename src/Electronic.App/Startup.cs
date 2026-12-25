using System.Text.Json;
using Electronic.Contract;
using Electronic.Contract.Panels;
using Electronic.Host;
using Electronic.Host.Mods;

namespace Electronic.App;

/// <summary>What the start gives the window: the mods loaded and the texts to say messages with.</summary>
internal sealed record Loaded(LoadedMods Mods, MessageFormatter Formatter);

/// <summary>What the program does when it starts: it loads the mods and tells which did.</summary>
internal static class Startup
{
    /// <summary>Writes the report to <paramref name="output"/> and to the log file, which it replaces.</summary>
    public static Loaded Run(AppFolders folders, TextWriter output)
    {
        var problems = new List<Message>();
        var texts = ProgramTexts(folders, output);
        try
        {
            // Made empty, so that the player finds where mods go.
            Directory.CreateDirectory(folders.PlayerMods);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            problems.Add(new("report.no-player-folder", MessageArgument.Raw("message", error.Message)));
        }

        var mods = ModLoader.Load(new(folders.ShippedMods, folders.PlayerMods)
        {
            Program = new HostRegistration(),
            PanelsContract = typeof(IPanel).Assembly,
        });
        var all = mods.Texts.TryGetValue("en", out var english) ? AppTexts.Override(texts, english) : texts;
        var formatter = new MessageFormatter(all);
        var lines = LoadReport.Lines(folders, mods, problems, formatter);
        foreach (var line in lines)
            output.WriteLine(line);

        try
        {
            File.WriteAllLines(folders.LogFile, lines);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            output.WriteLine(formatter.Format(new(
                "report.no-log", MessageArgument.Raw("file", folders.LogFile), MessageArgument.Raw("message", error.Message))));
        }

        return new(mods, formatter);
    }

    private static IReadOnlyDictionary<string, string> ProgramTexts(AppFolders folders, TextWriter output)
    {
        var file = AppTexts.File(folders.Program);
        try
        {
            return AppTexts.Read(file);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            // Not a key: the file of the texts is what failed. The report still says its keys and arguments.
            output.WriteLine($"The texts of the program could not be read from {file}: {error.Message}");
            return new Dictionary<string, string>();
        }
    }
}
