namespace Electronic.Contract.Tests;

public sealed class PaintingTests
{
    [Fact]
    public void A_path_starts_where_its_builder_does_and_stays_as_it_was_built()
    {
        var builder = new PaintPathBuilder(new(0, 0)).LineTo(new(100, 0));

        var path = builder.Build();
        builder.Close();

        Assert.Equal([new MoveTo(new(0, 0)), new LineTo(new(100, 0))], path.Segments);
    }

    [Fact]
    public void A_text_is_a_message_to_translate_or_a_marking()
    {
        var translated = PaintText.Translated(new Message("part.led"));
        var marking = PaintText.Raw("74HC00");

        Assert.Equal((new Message("part.led"), null), (translated.Message, translated.Marking));
        Assert.Equal((null, "74HC00"), (marking.Message, marking.Marking));
        Assert.Equal(translated, PaintText.Translated(new Message("part.led")));
    }
}
