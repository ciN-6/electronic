using System.Reflection;
using Electronic.Host.Mods;
using Electronic.Tests;

namespace Electronic.Host.Tests;

/// <summary>A self-contained publish puts the framework beside the program: the folder cannot tell them apart.</summary>
public sealed class ProgramAssembliesTests : IDisposable
{
    private readonly TemporaryFolder _publish = new("publish-");

    public void Dispose() => _publish.Dispose();

    [Theory]
    [InlineData(typeof(object), true)]
    [InlineData(typeof(System.Text.Json.JsonDocument), true)]
    [InlineData(typeof(LoadedMods), false)]
    [InlineData(typeof(Contract.IModClass), false)]
    public void The_framework_is_told_apart_wherever_its_files_lie(Type type, bool framework)
    {
        var file = Path.Combine(_publish.Path, Path.GetFileName(type.Assembly.Location));
        File.Copy(type.Assembly.Location, file);

        Assert.Equal(framework, IsFrameworkFile(file));
    }

    [Fact]
    public void Every_assembly_of_the_framework_is_known_as_its_own()
    {
        var files = Directory.GetFiles(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "System.*.dll")
            .Concat(Directory.GetFiles(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "Microsoft.*.dll"))
            // Native libraries bear such names too.
            .Where(IsManaged)
            .ToList();

        Assert.True(files.Count > 100);
        Assert.All(files, file => Assert.True(IsFrameworkFile(file), file));
    }

    private static bool IsManaged(string file)
    {
        try
        {
            AssemblyName.GetAssemblyName(file);
            return true;
        }
        catch (BadImageFormatException)
        {
            return false;
        }
    }

    private static bool IsFrameworkFile(string file) =>
        (bool)typeof(LoadedMods).Assembly.GetType("Electronic.Host.Mods.ProgramAssemblies", throwOnError: true)!
            .GetMethod("IsFrameworkFile", BindingFlags.Public | BindingFlags.Static)!
            .Invoke(null, [file])!;
}
