using System.Text.Json;
using Electronic.Contract;
using Electronic.Contract.Panels;
using Electronic.Host;
using Electronic.Host.Mods;

namespace Electronic.App;

/// <summary>The mods loaded and the texts to say messages with, theirs over the program's.</summary>
internal sealed record Loaded(LoadedMods Mods, MessageFormatter Formatter);

/// <summary>What the program has before any mod: its own texts, and what went wrong on the way.</summary>
internal sealed record Prepared(IReadOnlyDictionary<string, string> Texts, IReadOnlyList<Message> Problems);

/// <summary>What the program does when it starts, and what it says of the mods it loads.</summary>
internal static class Startup
{
    public static ModLoaderOptions Options(AppFolders folders) => new(folders.ShippedMods, folders.PlayerMods)
    {
        Program = new HostRegistration(),
        PanelsContract = typeof(IPanel).Assembly,
    };

    /// <summary>Loads every mod and reports them, as <c>--report-only</c> does.</summary>
    public static Loaded Run(AppFolders folders, TextWriter output)
    {
        var start = Begin(folders, output);
        return Report(folders, ModLoader.Load(Options(folders)), start, output);
    }

    public static Prepared Begin(AppFolders folders, TextWriter output)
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

        return new(texts, problems);
    }

    /// <summary>Writes the report of a load to <paramref name="output"/> and to the log file, which it replaces.</summary>
    public static Loaded Report(AppFolders folders, LoadedMods mods, Prepared start, TextWriter output)
    {
        var all = mods.Texts.TryGetValue("en", out var english) ? AppTexts.Override(start.Texts, english) : start.Texts;
        var formatter = new MessageFormatter(all);
        var lines = LoadReport.Lines(folders, mods, start.Problems, formatter);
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
