namespace Electronic.Architecture.Tests;

public sealed class StructureAnalyzerRuleTests : IDisposable
{
    private const string Analyzer = "../../../tools/Electronic.Structure/Electronic.Structure.csproj";

    private readonly FaultyRepository _repository = new();

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void Core_is_built_with_the_analyzer_of_its_folders()
    {
        Repository.AssertNoFault(StructureAnalyzerRule.Faults(Repository.Root));
    }

    [Theory]
    [InlineData($"""<ProjectReference Include="{Analyzer}" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />""")]
    [InlineData("""<ProjectReference Include="..\Electronic.Structure.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="False" />""")]
    public void A_reference_as_analyzer_is_accepted(string item)
    {
        Project(item);

        Assert.Empty(Faults());
    }

    [Theory]
    [InlineData("")]
    [InlineData($"""<ProjectReference Include="{Analyzer}" />""")]
    [InlineData($"""<ProjectReference Include="{Analyzer}" ReferenceOutputAssembly="false" />""")]
    [InlineData($"""<ProjectReference Include="{Analyzer}" OutputItemType="Analyzer" />""")]
    public void Core_without_the_analyzer_is_a_fault(string item)
    {
        Project(item);

        Assert.StartsWith("mods/core/Core/Core.csproj:1: Core does not run Electronic.Structure", Assert.Single(Faults()));
    }

    private void Project(string item) => _repository.Write(
        "mods/core/Core/Core.csproj", $"<Project><ItemGroup>{item}</ItemGroup></Project>");

    private IReadOnlyList<string> Faults() => StructureAnalyzerRule.Faults(_repository.Root);
}
