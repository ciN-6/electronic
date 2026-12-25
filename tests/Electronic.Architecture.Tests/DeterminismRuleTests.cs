namespace Electronic.Architecture.Tests;

public sealed class DeterminismRuleTests : IDisposable
{
    private const string Engine = "src/Electronic.Simulation/Electronic.Simulation.csproj";
    private const string Core = "mods/core/Core/Core.csproj";

    private const string Analyzer = """
        <ProjectReference Include="../../modding/Electronic.Analyzers/Electronic.Analyzers.csproj"
                          OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
        """;

    private const string Exemption = """
        # Panels only show.
        [Panels/**.cs]
        dotnet_diagnostic.ELD0001.severity = none
        dotnet_diagnostic.ELD0002.severity = none
        """;

    private readonly FaultyRepository _repository = new();

    public DeterminismRuleTests()
    {
        Project(Engine, Analyzer);
        Project(Core, Analyzer);
        _repository.Write("mods/core/Core/.editorconfig", Exemption);
    }

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void The_engine_and_Core_run_the_analyzer_and_nothing_silences_it()
    {
        Repository.AssertNoFault(DeterminismRule.Faults(Repository.Root));
    }

    [Fact]
    public void The_exemption_of_the_panels_is_allowed()
    {
        Assert.Empty(Faults());
    }

    [Theory]
    [InlineData(Engine, "")]
    [InlineData(Core, "")]
    [InlineData(Core, """<ProjectReference Include="x/Electronic.Analyzers.csproj" ReferenceOutputAssembly="false" />""")]
    [InlineData(Core, """<ProjectReference Include="x/Other.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />""")]
    public void A_project_that_does_not_run_the_analyzer_is_a_fault(string project, string items)
    {
        Project(project, items);

        Assert.Equal([$"{project}: it must run Electronic.Analyzers, referenced with OutputItemType=\"Analyzer\"."], Faults());
    }

    [Theory]
    [InlineData(".editorconfig", "[*.cs]\ndotnet_diagnostic.ELD0001.severity = none")]
    [InlineData("src/.editorconfig", "[*.cs]\ndotnet_diagnostic.eld0002.severity = suggestion")]
    [InlineData("src/Electronic.Simulation/Nets/.editorconfig", "[*.cs]\ndotnet_diagnostic.ELD0001.severity = none")]
    [InlineData("mods/.editorconfig", "[core/Core/Panels/**.cs]\ndotnet_diagnostic.ELD0001.severity = none")]
    [InlineData("mods/core/Core/Panels/.editorconfig", "[*.cs]\ndotnet_diagnostic.ELD0001.severity = none")]
    [InlineData("mods/core/Core/.editorconfig", "[Parts/**.cs]\ndotnet_diagnostic.ELD0001.severity = none")]
    [InlineData("mods/core/Core/.editorconfig", "[**.cs]\ndotnet_diagnostic.ELD0001.severity = none")]
    [InlineData(".editorconfig", "[*.cs]\ndotnet_analyzer_diagnostic.category-Determinism.severity = none")]
    [InlineData(".editorconfig", "[*.cs]\ndotnet_analyzer_diagnostic.severity = none")]
    [InlineData(".editorconfig", "[*.cs]\ngenerated_code = true")]
    [InlineData("tools/quiet.globalconfig", "is_global = true\ndotnet_diagnostic.ELD0001.severity = none")]
    public void A_configuration_that_silences_the_analyzer_is_a_fault(string file, string content)
    {
        _repository.Write(file, content);

        var fault = Assert.Single(Faults());
        Assert.StartsWith($"{file}: line 2 silences the determinism analyzer", fault);
    }

    [Theory]
    [InlineData(".editorconfig", "[*.cs]\n# dotnet_diagnostic.ELD0001.severity = none")]
    [InlineData(".editorconfig", "[*.cs]\ndotnet_naming_symbols.private_field.applicable_kinds = field")]
    [InlineData("tests/.editorconfig", "[*.cs]\ndotnet_diagnostic.ELD0001.severity = none")]
    public void A_configuration_that_does_not_silence_it_in_the_two_projects_is_allowed(string file, string content)
    {
        _repository.Write(file, content);

        Assert.Empty(Faults());
    }

    [Theory]
    [InlineData("Directory.Build.props", "<NoWarn>$(NoWarn);ELD0001</NoWarn>")]
    [InlineData("mods/Directory.Build.targets", "<WarningsNotAsErrors>eld0002</WarningsNotAsErrors>")]
    [InlineData("tests/Core.Tests/Core.Tests.csproj", "<NoWarn>ELD0002</NoWarn>")]
    public void A_property_that_silences_the_analyzer_is_a_fault_anywhere(string file, string property)
    {
        _repository.Write(file, $"<Project><PropertyGroup>{property}</PropertyGroup></Project>");

        var fault = Assert.Single(Faults());
        Assert.StartsWith($"{file}: ", fault);
        Assert.Contains("silences the determinism analyzer", fault);
    }

    [Fact]
    public void A_NoWarn_on_a_reference_is_a_fault()
    {
        Project(Core, Analyzer + """<PackageReference Include="Avalonia" NoWarn="ELD0001" />""");

        Assert.StartsWith($"{Core}: NoWarn silences", Assert.Single(Faults()));
    }

    [Theory]
    [InlineData(Core, "RunAnalyzers")]
    [InlineData("Directory.Build.props", "RunAnalyzersDuringBuild")]
    public void Turning_the_analyzers_off_is_a_fault(string file, string property)
    {
        _repository.Write(file, $"<Project><PropertyGroup><{property}>false</{property}></PropertyGroup>"
            + $"<ItemGroup>{Analyzer}</ItemGroup></Project>");

        Assert.Equal([$"{file}: {property} silences the determinism analyzer; remove it."], Faults());
    }

    [Theory]
    [InlineData("#pragma warning disable ELD0001\nclass A;")]
    [InlineData("#pragma warning disable CS0168, ELD0002\nclass A;")]
    [InlineData("#pragma warning disable\nclass A;")]
    [InlineData("[System.Diagnostics.CodeAnalysis.SuppressMessage(\"Determinism\", \"ELD0001\")] class A;")]
    [InlineData("using System.Diagnostics.CodeAnalysis;\n[assembly: SuppressMessageAttribute(\"Determinism\", \"ELD0002:State\")]")]
    public void A_source_that_silences_the_analyzer_is_a_fault(string source)
    {
        _repository.Write("src/Electronic.Simulation/Quiet.cs", source);

        var fault = Assert.Single(Faults());
        Assert.StartsWith("src/Electronic.Simulation/Quiet.cs: ", fault);
        Assert.Contains("silences the determinism analyzer", fault);
    }

    [Theory]
    [InlineData("src/Electronic.Simulation/A.cs", "#pragma warning disable CS0168\n#pragma warning restore\nclass A;")]
    [InlineData("src/Electronic.Simulation/A.cs", "// #pragma warning disable ELD0001\nclass A;")]
    [InlineData("mods/core/Core/Panels/Shop.cs", "#pragma warning disable ELD0001\nclass Shop;")]
    [InlineData("tests/Core.Tests/A.cs", "#pragma warning disable ELD0001\nclass A;")]
    public void A_source_that_silences_nothing_the_analyzer_checks_is_allowed(string file, string source)
    {
        _repository.Write(file, source);

        Assert.Empty(Faults());
    }

    private void Project(string path, string items) =>
        _repository.Write(path, $"<Project><ItemGroup>{items}</ItemGroup></Project>");

    private IReadOnlyList<string> Faults() => DeterminismRule.Faults(_repository.Root);
}
