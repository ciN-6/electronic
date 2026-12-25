namespace Electronic.Architecture.Tests;

public sealed class CoreCompiledRuleTests : IDisposable
{
    private readonly FaultyRepository _repository = new();

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void The_types_of_Core_are_in_their_places()
    {
        Repository.AssertNoFault(CoreCompiledRule.Faults(Repository.Root));
    }

    [Theory]
    [InlineData("namespace Core { public class Stray; }", "Core.Stray")]
    [InlineData("namespace Core.Tools { public class Stray; }", "Core.Tools.Stray")]
    [InlineData("namespace Core.parts { public class Stray; }", "Core.parts.Stray")]
    [InlineData("namespace Core.PartsBin { public class Stray; }", "Core.PartsBin.Stray")]
    [InlineData("namespace Elsewhere.Parts { public class Stray; }", "Elsewhere.Parts.Stray")]
    [InlineData("public class Stray;", "Stray")]
    public void A_type_outside_the_five_folders_is_a_fault(string source, string type)
    {
        Assert.Equal(
            [$"{type} goes into Core.Panels, Core.Parts, Core.Rules, Core.Techs, Core.Validations: "
                + "only Core.CoreMod is at the root."],
            Faults(source));
    }

    [Fact]
    public void The_mod_class_and_the_types_of_the_five_folders_are_allowed()
    {
        Assert.Empty(Faults("""
            namespace Core { public sealed class CoreMod { public class Nested; } }
            namespace Core.Parts.Chips { public class Cpu : Electronic.Contract.IPart; }
            namespace Core.Panels { public class Shop : Electronic.Contract.Panels.IPanel; }
            namespace Core.Rules { public class Career : Electronic.Contract.IGameMode; }
            namespace Core.Techs { public class Tech; }
            namespace Core.Validations { public class Nop : Core.Contract.IValidation; }
            """));
    }

    [Theory]
    [InlineData("Panels", "Electronic.Contract.IPart", "Core.Parts")]
    [InlineData("Parts", "Electronic.Contract.Panels.IPanel", "Core.Panels")]
    [InlineData("Parts", "Electronic.Contract.IGameMode", "Core.Rules")]
    [InlineData("Rules", "Core.Contract.IValidation", "Core.Validations")]
    [InlineData("Panels", "Electronic.Contract.PartBase", "Core.Parts")]
    [InlineData("Rules", "Core.Contract.ITimedValidation", "Core.Validations")]
    [InlineData("Rules", "Core.Contract.Validation<int>", "Core.Validations")]
    public void A_type_in_the_folder_of_another_kind_is_a_fault(string folder, string parent, string expected)
    {
        var fault = Assert.Single(Faults($$"""namespace Core.{{folder}} { public class Stray : {{parent}}; }"""));

        Assert.StartsWith($"Core.{folder}.Stray is a", fault);
        Assert.EndsWith($"it goes into {expected}.", fault);
    }

    [Fact]
    public void A_kind_inherited_from_a_type_of_Core_is_seen()
    {
        var faults = Faults("""
            namespace Core.Parts { public abstract class Chip : Electronic.Contract.IPart; }
            namespace Core.Rules { public class Cpu : Core.Parts.Chip; }
            """);

        Assert.Equal(["Core.Rules.Cpu is a part: it goes into Core.Parts."], faults);
    }

    [Fact]
    public void A_nested_type_is_checked_for_its_kind()
    {
        var faults = Faults("""
            namespace Core.Rules { public class Career { public class Cpu : Electronic.Contract.IPart; } }
            """);

        Assert.Equal(["Core.Rules.Career+Cpu is a part: it goes into Core.Parts."], faults);
    }

    [Fact]
    public void Types_added_by_the_compiler_and_by_Avalonia_are_ignored()
    {
        // Nullable annotations and the lambda make the compiler add attributes and a closure class.
        Assert.Empty(Faults("""
            #nullable enable
            namespace Core.Parts { public class Led { public System.Func<string?> Name(int i) => () => i.ToString(); } }
            namespace CompiledAvaloniaXaml { public class XamlIlHelpers; }
            namespace Core { [System.Runtime.CompilerServices.CompilerGenerated] public class Generated; }
            """));
    }

    [Fact]
    public void A_type_in_a_namespace_of_the_compiler_is_not_ignored_without_its_mark()
    {
        Assert.Single(Faults("namespace System.Runtime.CompilerServices { public class Stray; }"));
    }

    [Fact]
    public void A_missing_assembly_is_an_error()
    {
        var error = Assert.Throws<FileNotFoundException>(() => CoreCompiledRule.Faults(_repository.Root));

        Assert.Contains("build the solution first", error.Message);
    }

    private IReadOnlyList<string> Faults(string source)
    {
        _repository.CompileCore(source);
        return CoreCompiledRule.Faults(_repository.Root);
    }
}
