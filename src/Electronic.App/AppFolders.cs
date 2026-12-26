namespace Electronic.App;

/// <summary>Where the program finds its mods and texts, and where it keeps what belongs to the player.</summary>
/// <param name="program">The folder of the executable.</param>
/// <param name="data">The data folder of the player.</param>
internal sealed class AppFolders(string program, string data)
{
    private const string Mods = "mods";

    // Without DoNotVerify, a system where the folder does not exist yet gives an empty path.
    public static string DefaultData => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "electronic");

    public string Program { get; } = Path.GetFullPath(program);

    public string ShippedMods => Path.Combine(Program, Mods);

    public string PlayerMods => Path.Combine(Path.GetFullPath(data), Mods);

    public string Saves => Path.Combine(Path.GetFullPath(data), "saves");

    public string LogFile => Path.Combine(Path.GetFullPath(data), "log.txt");
}
