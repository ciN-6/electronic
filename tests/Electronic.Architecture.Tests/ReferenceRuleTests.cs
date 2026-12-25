namespace Electronic.Architecture.Tests;

public sealed class ReferenceRuleTests : IDisposable
{
    private readonly FaultyRepository _repository = new();

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void The_repository_references_only_what_the_table_allows()
    {
        Repository.AssertNoFault(ReferenceRule.Faults(Repository.Root));
    }

    [Fact]
    public void Every_row_of_the_table_has_a_project()
    {
        Repository.AssertNoFault(ReferenceRule.RowsWithoutProject(Repository.Root));
    }

    [Fact]
    public void A_reference_its_row_does_not_allow_is_a_fault()
    {
        Project("src/Electronic.Host", """<ProjectReference Include="..\Electronic.App\Electronic.App.csproj" />""");

        Assert.Equal(
            ["src/Electronic.Host/Electronic.Host.csproj: Electronic.Host may not reference Electronic.App; "
                + "its row allows only Electronic.Contract, Electronic.Simulation."],
            Faults());
    }

    [Fact]
    public void A_production_project_without_a_row_is_a_fault()
    {
        Project("src/Electronic.Extra");

        var fault = Assert.Single(Faults());
        Assert.StartsWith("src/Electronic.Extra/Electronic.Extra.csproj: Electronic.Extra has no row", fault);
    }

    [Theory]
    [InlineData("Avalonia")]
    [InlineData("avalonia.Desktop")]
    [InlineData("Semi.Avalonia")]
    public void An_Avalonia_package_outside_a_yes_project_is_a_fault(string package)
    {
        Project("src/Electronic.Host", $"""<PackageReference Include="{package}" Version="12.2.1" />""");

        Assert.Equal(
            [$"src/Electronic.Host/Electronic.Host.csproj: package {package} goes only in "
                + "Core, Electronic.App, Electronic.Contract.Panels."],
            Faults());
    }

    [Fact]
    public void An_Avalonia_package_in_a_yes_project_is_allowed()
    {
        Project("src/Electronic.App", """<PackageReference Include="Avalonia" Version="12.2.1" />""");

        Assert.Empty(Faults());
    }

    [Theory]
    [InlineData("modding/Electronic.Analyzers")]
    [InlineData("tools/Electronic.Structure")]
    public void An_analyzer_references_no_project_and_only_Roslyn(string folder)
    {
        Project(folder, """
            <ProjectReference Include="../Electronic.Contract/Electronic.Contract.csproj" />
            <PackageReference Include="Microsoft.CodeAnalysis.CSharp" Version="5.0.0" />
            <PackageReference Include="Newtonsoft.Json" Version="13.0.3" />
            """);

        Assert.Collection(
            Faults(),
            fault => Assert.Contains("may not reference Electronic.Contract; its row allows no project.", fault),
            fault => Assert.Contains("package Newtonsoft.Json does not go here", fault));
    }

    [Theory]
    [InlineData("src/Electronic.App")]
    [InlineData("mods/sandbox/Sandbox")]
    [InlineData("tests/Electronic.Integration.Tests")]
    [InlineData("tests/mods/probe")]
    [InlineData("bench/Electronic.Benchmarks")]
    public void Only_the_tests_of_Core_reference_Core(string folder)
    {
        Project(folder, """<ProjectReference Include="..\..\mods\core\Core\Core.csproj" />""");

        var fault = Assert.Single(Faults());
        Assert.StartsWith(folder + "/", fault);
        Assert.EndsWith("may not reference Core; only Core.Tests does, the others load it through the loader.", fault);
    }

    [Fact]
    public void The_tests_of_Core_may_reference_Core()
    {
        Project("tests/Core.Tests", """<ProjectReference Include="../../mods/core/Core/Core.csproj" />""");

        Assert.Empty(Faults());
    }

    [Theory]
    [InlineData("""<ProjectReference Include="x/Core.csproj" ReferenceOutputAssembly="false" />""")]
    [InlineData("""<ProjectReference Include="x/Core.csproj" referenceoutputassembly="False" />""")]
    [InlineData("""<ProjectReference Include="x/Core.csproj"><ReferenceOutputAssembly>FALSE</ReferenceOutputAssembly></ProjectReference>""")]
    public void A_reference_that_gives_no_assembly_does_not_count(string reference)
    {
        Project("src/Electronic.Host", reference);

        Assert.Empty(Faults());
    }

    [Fact]
    public void Build_outputs_are_not_read()
    {
        Project("src/Electronic.Host/obj");
        Project("src/Electronic.Host/bin");

        Assert.Empty(Faults());
    }

    private IReadOnlyList<string> Faults() => ReferenceRule.Faults(_repository.Root);

    private void Project(string folder, string items = "")
    {
        var name = folder.EndsWith("/obj") || folder.EndsWith("/bin") ? "Stray" : Path.GetFileName(folder);
        _repository.Write($"{folder}/{name}.csproj", $"<Project><ItemGroup>{items}</ItemGroup></Project>");
    }
}
