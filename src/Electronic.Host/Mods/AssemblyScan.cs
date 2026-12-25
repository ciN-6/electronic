using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Electronic.Host.Mods;

/// <summary>A .NET assembly of a mod's folder: what it is and what it references, read without loading it.</summary>
internal sealed record AssemblyFile(string Path, string Name, IReadOnlyList<string> References);

internal static class AssemblyScan
{
    /// <summary>The assemblies at the top of a mod's folder; native libraries are left alone.</summary>
    public static List<AssemblyFile> Folder(string mod, string folder)
    {
        try
        {
            return [.. Directory.EnumerateFiles(folder)
                .Where(file => file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.Ordinal)
                .Select(Read)
                .OfType<AssemblyFile>()];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ModFault(mod, ModMessages.Unreadable(exception.Message), folder);
        }
    }

    private static AssemblyFile? Read(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            using var image = new PEReader(stream);
            if (!image.HasMetadata)
                return null;

            var reader = image.GetMetadataReader();
            return reader.IsAssembly
                ? new(
                    file,
                    reader.GetString(reader.GetAssemblyDefinition().Name),
                    [.. reader.AssemblyReferences.Select(handle => reader.GetString(reader.GetAssemblyReference(handle).Name))])
                : null;
        }
        catch (BadImageFormatException)
        {
            return null;
        }
    }
}
