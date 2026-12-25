using System.Reflection;

namespace Electronic.Integration.Tests;

/// <summary>The output folder of the program, with its mods, and copies of it to add faulty mods to.</summary>
internal static class ProgramOutput
{
    public static string Folder { get; } = Find();

    public static void CopyTo(string source, string target)
    {
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }

    /// <summary>A mod whose manifest names an assembly it does not have.</summary>
    public static void AddFaultyMod(string mods)
    {
        var folder = Directory.CreateDirectory(Path.Combine(mods, "faulty")).FullName;
        File.WriteAllText(Path.Combine(folder, "mod.json"), """
            {
              "id": "faulty", "name": "Faulty", "version": "2.0.0", "host": "0.1.0",
              "assembly": "Faulty.dll", "class": "Faulty.Mod"
            }
            """);
    }

    private static string Find()
    {
        var configuration = typeof(ProgramOutput).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "Configuration").Value!;
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Electronic.slnx")))
                return Path.Combine(folder.FullName, "src", "Electronic.App", "bin", configuration, "net10.0");
        }

        throw new DirectoryNotFoundException($"Electronic.slnx not found above {AppContext.BaseDirectory}.");
    }
}
