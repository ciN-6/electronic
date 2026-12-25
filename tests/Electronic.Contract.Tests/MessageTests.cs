namespace Electronic.Contract.Tests;

public sealed class MessageTests
{
    private static Message Sample(string text, string last) => new(
        "key",
        MessageArgument.Raw("a", text),
        MessageArgument.List("b", ["one", last]),
        MessageArgument.Number("c", 3),
        MessageArgument.Key("d", "other.key"),
        MessageArgument.Nested("e", new Message("inner", MessageArgument.List("f", [last]))));

    [Fact]
    public void Messages_with_the_same_key_and_arguments_are_equal()
    {
        Assert.Equal(Sample("x", "two"), Sample("x", "two"));
        Assert.Equal(Sample("x", "two").GetHashCode(), Sample("x", "two").GetHashCode());
    }

    [Fact]
    public void Messages_that_differ_by_an_argument_are_not_equal()
    {
        Assert.NotEqual(Sample("x", "two"), Sample("y", "two"));
        Assert.NotEqual(Sample("x", "two"), Sample("x", "three"));
        Assert.NotEqual(new Message("key"), new Message("key", MessageArgument.Number("c", 3)));
    }
}
