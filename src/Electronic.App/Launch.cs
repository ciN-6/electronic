namespace Electronic.App;

/// <summary>The program starts again, then opens the playthrough <paramref name="Id"/> with these mods left out.</summary>
internal sealed record Restart(string Id, IReadOnlySet<string> Accepted);

/// <summary>What the command line asks of the program.</summary>
/// <param name="Data">The data folder of the player; null for the system's.</param>
/// <param name="Open">The id of the playthrough to open at once.</param>
/// <param name="Accepted">The mods the player said to open it without.</param>
internal sealed record Launch(string? Data, bool ReportOnly, string? Open, IReadOnlySet<string> Accepted)
{
    public const string Usage = "Usage: Electronic.App [--data <folder>] [--open <id> [--accept <mod,mod>]] [--report-only]";

    /// <returns>Null when the line is not one of <see cref="Usage"/>.</returns>
    public static Launch? Parse(IReadOnlyList<string> args)
    {
        var reportOnly = false;
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] == "--report-only")
                reportOnly = true;
            else if (args[i] is not ("--data" or "--open" or "--accept") || i + 1 == args.Count || !values.TryAdd(args[i], args[++i]))
                return null;
        }

        var open = values.GetValueOrDefault("--open");
        var accepted = values.GetValueOrDefault("--accept");
        if (accepted is not null && open is null)
            return null;

        return new(
            values.GetValueOrDefault("--data"), reportOnly, open,
            (accepted ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal));
    }

    /// <summary>How to start the program again.</summary>
    /// <param name="process">The executable running: the program's own, or <c>dotnet</c>.</param>
    /// <param name="assembly">The program's assembly, which <c>dotnet</c> is to run.</param>
    public static (string File, IReadOnlyList<string> Arguments) Again(
        string process, string assembly, string data, Restart restart)
    {
        List<string> arguments = [];
        if (Path.GetFileNameWithoutExtension(process).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            arguments.Add(assembly);
        arguments.AddRange(["--data", data, "--open", restart.Id]);
        if (restart.Accepted.Count > 0)
            arguments.AddRange(["--accept", string.Join(',', restart.Accepted.Order(StringComparer.Ordinal))]);
        return (process, arguments);
    }
}
