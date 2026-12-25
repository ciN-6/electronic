namespace Electronic.Architecture.Tests;

public sealed class CoreAxamlRuleTests : IDisposable
{
    private readonly FaultyRepository _repository = new();

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void The_axaml_of_Core_keeps_the_folders_apart()
    {
        Repository.AssertNoFault(CoreAxamlRule.Faults(Repository.Root));
    }

    [Fact]
    public void Its_own_folder_and_the_contracts_are_allowed()
    {
        Write("Panels/Shop/View.axaml", """
            <UserControl xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                         xmlns:own="using:Core.Panels" xmlns:sub="clr-namespace:Core.Panels.Shop;assembly=Core"
                         xmlns:core="using:Core.Contract" xmlns:host="clr-namespace:Electronic.Contract;assembly=Electronic.Contract"
                         x:Class="Core.Panels.Shop.View"/>
            """);

        Assert.Empty(Faults());
    }

    [Theory]
    [InlineData("using:Core.Parts", "Core.Parts")]
    [InlineData("using:Core.Rules.Money", "Core.Rules.Money")]
    [InlineData("clr-namespace:Core.Techs", "Core.Techs")]
    [InlineData("clr-namespace:Core.Validations;assembly=Core", "Core.Validations")]
    [InlineData("using:Core", "Core")]
    [InlineData("clr-namespace:Core;assembly=Core", "Core")]
    public void The_namespace_of_another_folder_or_of_the_root_is_a_fault(string value, string named)
    {
        Write("Panels/View.axaml", $"<UserControl>\n  <Grid\n      xmlns:other=\"{value}\"/>\n</UserControl>");

        Assert.Equal(
            [$"mods/core/Core/Panels/View.axaml:3: Core.Panels names {named}: a folder sees no other; "
                + "go through the host, Core.Contract or an id."],
            Faults());
    }

    [Theory]
    [InlineData("Core.Rules.View")]
    [InlineData("Core.View")]
    [InlineData("Core.Contract.View")]
    [InlineData("View")]
    public void A_class_outside_the_folder_of_its_file_is_a_fault(string type)
    {
        Write("Panels/View.axaml",
            $"<UserControl xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"\n    x:Class=\"{type}\"/>");

        Assert.Equal(
            [$"mods/core/Core/Panels/View.axaml:2: x:Class {type} is not in Core.Panels, the folder of the file."],
            Faults());
    }

    [Fact]
    public void A_file_outside_the_folders_names_none()
    {
        Write("App.axaml", "<Application xmlns:p=\"using:Core.Panels\"/>");

        Assert.StartsWith("mods/core/Core/App.axaml:1: Core names Core.Panels:", Assert.Single(Faults()));
    }

    private void Write(string file, string source) => _repository.Write("mods/core/Core/" + file, source);

    private IReadOnlyList<string> Faults() => CoreAxamlRule.Faults(_repository.Root);
}
