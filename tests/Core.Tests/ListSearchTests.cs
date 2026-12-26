using Core.Panels.Shared;

namespace Core.Tests;

/// <summary>The matching rule of the search field of the Shop and the Inventory.</summary>
/// <remarks>Brought over from ListSearchTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class ListSearchTests
{
    [Theory]
    [InlineData("220 res", "Resistor, 220 Ω", true)]
    [InlineData("hc00", "74HC00 quad NAND", true)]
    [InlineData("1k", "Resistor, 1 kΩ", true)]
    [InlineData("RESISTOR", "resistor, 220 Ω", true)]
    [InlineData("res 220", "Resistor, 220 Ω", true)]
    [InlineData("sist", "Resistor, 220 Ω", true)]
    [InlineData("  220   res  ", "Resistor, 220 Ω", true)]
    [InlineData("resistance", "Résistance, 220 Ω", true)]
    [InlineData("RÉSISTANCE", "Resistance", true)]
    [InlineData("1 k", "Resistor, 1kΩ", true)]
    [InlineData("470", "Resistor, 220 Ω", false)]
    [InlineData("resitor", "Resistor, 220 Ω", false)]
    [InlineData("res 470", "Resistor, 220 Ω", false)]
    [InlineData("", "Resistor, 220 Ω", true)]
    [InlineData("   ", "Resistor, 220 Ω", true)]
    public void A_name_matches_when_it_holds_every_word_typed_whatever_the_case_the_accents_and_the_spaces(
        string typed, string name, bool expected) => Assert.Equal(expected, ListSearch.Matches(typed, name));
}
