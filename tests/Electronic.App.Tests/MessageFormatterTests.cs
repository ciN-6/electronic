using Electronic.Contract;

namespace Electronic.App.Tests;

public sealed class MessageFormatterTests
{
    [Fact]
    public void Placeholders_take_the_arguments_of_their_names()
    {
        var formatted = Format(
            "{id} has {count} of {list}",
            MessageArgument.Raw("id", "a"),
            MessageArgument.Number("count", -12),
            MessageArgument.List("list", ["b", "c"]));

        Assert.Equal("a has -12 of b, c", formatted);
    }

    [Fact]
    public void Keys_and_nested_messages_are_translated()
    {
        var formatter = Formatter(("outer", "{what}: {reason}"), ("word", "Price"), ("inner", "below {low}"));

        var formatted = formatter.Format(new("outer",
            MessageArgument.Key("what", "word"),
            MessageArgument.Nested("reason", new("inner", MessageArgument.Number("low", 0)))));

        Assert.Equal("Price: below 0", formatted);
    }

    [Theory]
    [InlineData("part.lcd-8x1", "lcd-8x1")]
    [InlineData("tech.lcd", "tech.lcd")]
    public void A_part_whose_mod_is_gone_with_its_name_is_said_by_its_id(string key, string said) =>
        Assert.Equal(said, Format("{part}", MessageArgument.Key("part", key)));

    [Theory]
    [InlineData("", "Lost.")]
    [InlineData("a", "Lost. Missing: a.")]
    public void A_conditional_text_is_said_only_when_its_argument_is_not_empty(string missing, string expected)
    {
        var formatted = Format(
            "Lost.{missing,  Missing: {missing}.}",
            MessageArgument.List("missing", missing == "" ? [] : [missing]));

        Assert.Equal(expected, formatted);
    }

    [Fact]
    public void An_unknown_key_is_shown_with_its_arguments()
    {
        var formatted = Formatter().Format(new(
            "mod.unsaid", MessageArgument.Raw("part", "led"), MessageArgument.Number("max", 3)));

        Assert.Equal("mod.unsaid (part: led; max: 3)", formatted);
        Assert.Equal("mod.unsaid", Formatter().Format(new("mod.unsaid")));
    }

    // Texts come from mods: none may throw.
    [Theory]
    [InlineData("{other} {} { id } {0} {", "{other} {} { id } {0} {")]
    [InlineData("{id, {id}", "{id, x")]
    [InlineData("}{id}}", "}x}")]
    public void What_is_not_a_placeholder_is_left_as_it_is(string text, string expected)
    {
        Assert.Equal(expected, Format(text, MessageArgument.Raw("id", "x")));
    }

    [Fact]
    public void The_value_of_an_argument_is_not_read_as_a_placeholder()
    {
        var formatted = Format("{a}{b}", MessageArgument.Raw("a", "{b}"), MessageArgument.Raw("b", "y"));

        Assert.Equal("{b}y", formatted);
    }

    [Fact]
    public void The_placeholders_of_a_text_include_those_of_its_conditional_texts()
    {
        Assert.Equal(["a", "b"], MessageFormatter.Placeholders("{a, then {b}} {a}"));
    }

    private static string Format(string text, params MessageArgument[] arguments) =>
        Formatter(("key", text)).Format(new("key", arguments));

    private static MessageFormatter Formatter(params (string Key, string Text)[] texts) =>
        new(texts.ToDictionary(t => t.Key, t => t.Text));
}
