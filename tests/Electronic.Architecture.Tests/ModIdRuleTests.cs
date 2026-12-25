namespace Electronic.Architecture.Tests;

public sealed class ModIdRuleTests : IDisposable
{
    private readonly FaultyRepository _repository = new();

    public ModIdRuleTests()
    {
        _repository.Write("mods/core/mod.json", "{}");
        _repository.Write("tests/mods/better-leds/mod.json", "{}");
    }

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void The_program_names_no_mod()
    {
        Repository.AssertNoFault(ModIdRule.Faults(Repository.Root));
    }

    [Theory]
    [InlineData("\"core\"")]
    [InlineData("\"better-leds\"")]
    [InlineData("@\"core\"")]
    [InlineData("\"c\\u006Fre\"")]
    [InlineData("\"\"\"core\"\"\"")]
    [InlineData("\"core\"u8.ToString()")]
    [InlineData("\"\"\"core\"\"\"u8.ToString()")]
    [InlineData("$\"core\"")]
    [InlineData("$\"core{1}\"")]
    [InlineData("$\"\"\"core\"\"\"")]
    public void The_id_of_a_mod_in_a_source_is_a_fault(string literal)
    {
        _repository.Write("src/Electronic.Host/Loader.cs", $"class Loader\n{{\n    string Id = {literal};\n}}");

        var fault = Assert.Single(Faults());
        Assert.StartsWith("src/Electronic.Host/Loader.cs:3: \"", fault);
        Assert.EndsWith("\" is the id of a mod: the program names none.", fault);
    }

    [Fact]
    public void A_multiline_raw_string_that_holds_the_id_alone_is_a_fault()
    {
        _repository.Write("src/A.cs", "class A\n{\n    string Id = \"\"\"\n        core\n        \"\"\";\n}");

        Assert.StartsWith("src/A.cs:3: ", Assert.Single(Faults()));
    }

    [Fact]
    public void A_text_that_only_holds_the_id_and_a_comment_are_allowed()
    {
        _repository.Write("src/Electronic.Host/Loader.cs", """
            // "core"
            /// <summary>"core"</summary>
            class Core { string[] Texts = ["score", "core-values", "core.w65c02s", "Core", " core", $"a.core{1}"]; }
            """);
        _repository.Write("src/Electronic.App/Window.axaml", """
            <Window Title="core values"><!-- core --><TextBlock Text="score"/></Window>
            """);
        _repository.Write("src/Electronic.App/Electronic.App.csproj", """<Project><P Include="core"/></Project>""");
        _repository.Write("src/Electronic.App/obj/Generated.cs", "class G { string Id = \"core\"; }");

        Assert.Empty(Faults());
    }

    [Theory]
    [InlineData("<Window>\n  <TextBlock Text=\"core\"/>\n</Window>", 2)]
    [InlineData("<Window>\n  <TextBlock\n      Tag=\"better-leds\"/>\n</Window>", 3)]
    [InlineData("<Window>\n  <TextBlock>core</TextBlock>\n</Window>", 2)]
    [InlineData("<Window>\n  <TextBlock>\n    core\n  </TextBlock>\n</Window>", 3)]
    [InlineData("<Window>\n  <TextBlock><![CDATA[core]]></TextBlock>\n</Window>", 2)]
    public void The_id_of_a_mod_in_axaml_is_a_fault(string source, int line)
    {
        _repository.Write("src/Electronic.App/Window.axaml", source);

        Assert.StartsWith($"src/Electronic.App/Window.axaml:{line}: ", Assert.Single(Faults()));
    }

    private IReadOnlyList<string> Faults() => ModIdRule.Faults(_repository.Root);
}
