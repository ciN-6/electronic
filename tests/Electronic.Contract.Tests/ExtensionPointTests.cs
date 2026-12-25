namespace Electronic.Contract.Tests;

public sealed class ExtensionPointTests
{
    [Theory]
    [InlineData("techs")]
    [InlineData("opcode-tables-2")]
    public void An_id_of_lowercase_letters_digits_and_hyphens_is_taken(string id)
    {
        Assert.Equal(id, new ExtensionPoint<int>(id).Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Techs")]
    [InlineData("op_codes")]
    [InlineData("parts/chips")]
    [InlineData("lcd.8x1")]
    [InlineData("é")]
    public void Any_other_id_throws(string id)
    {
        Assert.Throws<ArgumentException>(() => new ExtensionPoint<int>(id));
    }
}
