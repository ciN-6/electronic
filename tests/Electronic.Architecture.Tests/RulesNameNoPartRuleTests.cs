namespace Electronic.Architecture.Tests;

public sealed class RulesNameNoPartRuleTests : IDisposable
{
    private readonly FaultyRepository _repository = new();

    public RulesNameNoPartRuleTests()
    {
        _repository.Write("mods/core/Core/Parts/Chips/w65c02s.part.json", "{}");
        _repository.Write("mods/core/Core/Parts/Lcd/lcd-8x1.blue.part.json", "{}");
    }

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void The_rules_of_Core_name_no_part()
    {
        Repository.AssertNoFault(RulesNameNoPartRule.Faults(Repository.Root));
    }

    [Theory]
    [InlineData("Shop.cs", "class Shop\n{\n    string Part = \"w65c02s\";\n}", "w65c02s")]
    [InlineData("Orders/Order.cs", "class Order\n{\n    string Part = $\"lcd-8x1\";\n}", "lcd-8x1")]
    [InlineData("career.axaml", "<A>\n  <B>\n    <C Part=\"w65c02s\"/></B></A>", "w65c02s")]
    public void The_id_of_a_part_in_the_rules_is_a_fault(string file, string source, string id)
    {
        _repository.Write("mods/core/Core/Rules/" + file, source);

        Assert.Equal(
            [$"mods/core/Core/Rules/{file}:3: \"{id}\" is the id of a part: the rules name none; "
                + "only techs and validations do."],
            Faults());
    }

    [Fact]
    public void A_part_is_named_outside_the_rules()
    {
        _repository.Write("mods/core/Core/Validations/Nop.cs", "class Nop { string Part = \"w65c02s\"; }");
        _repository.Write("mods/core/Core/Rules/Money.cs", "class Money { string Text = \"w65c02s.price\"; }");

        Assert.Empty(Faults());
    }

    private IReadOnlyList<string> Faults() => RulesNameNoPartRule.Faults(_repository.Root);
}
