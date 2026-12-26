namespace Electronic.Architecture.Tests;

public sealed class CoreSourceRuleTests : IDisposable
{
    private readonly FaultyRepository _repository = new();

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void The_sources_of_Core_are_in_their_places()
    {
        Repository.AssertNoFault(CoreSourceRule.Faults(Repository.Root));
    }

    [Fact]
    public void A_namespace_that_follows_the_folders_is_allowed()
    {
        Write("CoreMod.cs", "namespace Core; public sealed class CoreMod;");
        Write("Parts/Chips/Cpu.cs", "namespace Core.Parts.Chips; public class Cpu { public class Nested; }");
        Write("Rules/Money.cs", "namespace Core { namespace Rules { public record Money; public delegate void Paid(); } }");
        Write("obj/Generated.cs", "public class Generated;");

        Assert.Empty(Faults());
    }

    [Theory]
    [InlineData("class")]
    [InlineData("struct")]
    [InlineData("record")]
    [InlineData("interface")]
    [InlineData("enum")]
    public void A_namespace_that_is_not_the_folder_is_a_fault(string kind)
    {
        Write("Parts/Chips/Stray.cs", $"namespace Core.Rules; public {kind} Stray {{ }}");

        Assert.Equal(
            [
                "mods/core/Core/Parts/Chips/Stray.cs: Stray is in namespace Core.Rules; "
                    + "in this folder it goes into Core.Parts.Chips.",
            ],
            Faults());
    }

    [Fact]
    public void A_delegate_without_namespace_is_a_fault()
    {
        Write("Parts/Chips/Stray.cs", "public delegate void Stray();");

        var fault = Assert.Single(Faults());
        Assert.Contains("Stray is in no namespace", fault);
    }

    [Theory]
    [InlineData("namespace Core.Parts; public class Stray;")]
    [InlineData("namespace Core.Rules; public class Stray; public class Other;")]
    [InlineData("global using System;")]
    [InlineData("namespace Core.Parts;")]
    public void A_file_directly_in_Parts_is_one_fault_whatever_it_declares(string source)
    {
        Write("Parts/Stray.cs", source);

        Assert.Equal(["mods/core/Core/Parts/Stray.cs: a part's source file goes into its own folder under Parts/."], Faults());
    }

    [Theory]
    [InlineData("Stray.cs")]
    [InlineData("Tools/Stray.cs")]
    [InlineData("parts/Stray.cs")]
    [InlineData("Tools/CoreMod.cs")]
    public void A_file_outside_the_five_folders_is_a_fault(string file)
    {
        Write(file, "namespace Core; public class Stray;");

        Assert.Equal(
            [$"mods/core/Core/{file}: a source file goes into Panels/, Parts/, Rules/, Techs/, Validations/; "
                + "only CoreMod.cs is at the root."],
            Faults());
    }

    [Theory]
    [InlineData("GlobalUsings.cs", "global using System;")]
    [InlineData("AssemblyInfo.cs", "[assembly: System.CLSCompliant(false)]")]
    [InlineData("Tools/Empty.cs", "namespace Core.Tools;")]
    public void A_file_outside_the_five_folders_that_declares_no_type_is_allowed(string file, string source)
    {
        Write(file, source);

        Assert.Empty(Faults());
    }

    [Theory]
    [InlineData("public delegate void Stray();")]
    [InlineData("global using System; namespace Core { public class Stray; public class Other; }")]
    public void A_file_outside_the_five_folders_that_declares_a_type_is_one_fault(string source)
    {
        Write("GlobalUsings.cs", source);

        Assert.StartsWith("mods/core/Core/GlobalUsings.cs: a source file goes into", Assert.Single(Faults()));
    }

    private void Write(string file, string source) => _repository.Write("mods/core/Core/" + file, source);

    private IReadOnlyList<string> Faults() => CoreSourceRule.Faults(_repository.Root);
}
