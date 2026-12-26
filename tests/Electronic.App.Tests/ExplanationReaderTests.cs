using Electronic.App.Explanations;

namespace Electronic.App.Tests;

/// <summary>What an explanation's Markdown is read into, with no window.</summary>
/// <remarks>After ExplanationReaderTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class ExplanationReaderTests
{
    private static ExplanationDocument Read(string markdown) =>
        ExplanationReader.Read(markdown, id => id == "chip" ? 8 : null);

    [Fact]
    public void Headings_paragraphs_lists_and_code_are_read_in_order()
    {
        var document = Read("""
            # Title

            ## Section

            One **bold** and *slanted* `word`,
            on two lines.

            3. third
            4. fourth

            - bullet

            ```
            a  b
              c
            ```
            """);

        Assert.Equal(
            [
                "h1(Title)", "h2(Section)", "p(One <b>bold</b> and <i>slanted</i> `word`, on two lines.)",
                "ol3[p(third)|p(fourth)]", "ul[p(bullet)]", "code(a  b\n  c)",
            ],
            document.Blocks.Select(Say));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void Code_reads_the_same_whatever_the_line_endings_of_the_file(string newLine)
    {
        var document = Read(string.Join(newLine, "```", "a  b", "  c", "```", ""));

        Assert.Equal(["code(a  b\n  c)"], document.Blocks.Select(Say));
    }

    [Fact]
    public void A_table_keeps_its_header_and_its_alignments()
    {
        var table = Assert.IsType<Table>(Assert.Single(Read("""
            | Pin | Name |
            |---:|---|
            | 2 | RDY |
            """).Blocks));

        Assert.Equal([ColumnAlignment.Right, ColumnAlignment.Left], table.Alignments);
        Assert.Equal([true, false], table.Rows.Select(row => row.IsHeader));
        Assert.Equal(["2", "RDY"], table.Rows[1].Cells.Select(cell => string.Concat(cell.Select(Say))));
    }

    [Fact]
    public void Links_point_at_a_part_or_at_one_of_its_pins()
    {
        var document = Read("[the chip](part:chip) and [pin **8**](pin:chip/8)");

        var links = Assert.IsType<Paragraph>(Assert.Single(document.Blocks)).Inlines.OfType<Reference>().ToList();
        Assert.Equal([new ReferenceTarget("chip"), new ReferenceTarget("chip", 8)], links.Select(link => link.Target));
    }

    [Theory]
    [InlineData("[x](part:ghost)", "app.explanation-part")]
    [InlineData("[x](pin:ghost/1)", "app.explanation-part")]
    [InlineData("[x](pin:chip/9)", "app.explanation-pin")]
    [InlineData("[x](pin:chip)", "app.explanation-pin")]
    [InlineData("[x](https://example.com)", "app.explanation-link")]
    [InlineData("<https://example.com>", "app.explanation-link")]
    [InlineData("![x](a.png)", "app.explanation-image")]
    [InlineData("a <b>b</b>", "app.explanation-html")]
    public void What_a_line_holds_that_cannot_be_shown_is_said_in_its_place(string line, string key)
    {
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(Read(line).Blocks));

        Assert.Contains(paragraph.Inlines.OfType<UnreadableInline>(), inline => inline.Why.Key == key);
    }

    [Theory]
    [InlineData("<div>\nx\n</div>", "app.explanation-html")]
    [InlineData("> quoted", "app.explanation-block")]
    [InlineData("***", "app.explanation-block")]
    [InlineData("### Too deep", "app.explanation-heading")]
    [InlineData("Underlined\n===", "app.explanation-heading")]
    [InlineData("    indented", "app.explanation-block")]
    [InlineData("```pinout chip\n```", "app.explanation-figure")]
    public void A_block_that_cannot_be_shown_is_said_in_its_place_between_the_others(string block, string key)
    {
        var document = Read($"Before.\n\n{block}\n\nAfter.");

        Assert.Equal(["p(Before.)", $"?{key}", "p(After.)"], document.Blocks.Select(Say));
    }

    private static string Say(ExplanationBlock block) => block switch
    {
        Heading heading => $"h{heading.Level}({Say(heading.Inlines)})",
        Paragraph paragraph => $"p({Say(paragraph.Inlines)})",
        ExplanationList list => (list.Numbered ? $"ol{list.Start}" : "ul")
            + $"[{string.Join('|', list.Items.Select(item => string.Concat(item.Select(Say))))}]",
        CodeListing code => $"code({code.Code})",
        Unreadable unreadable => "?" + unreadable.Why.Key,
        _ => block.GetType().Name,
    };

    private static string Say(IReadOnlyList<ExplanationInline> inlines) => string.Concat(inlines.Select(Say));

    private static string Say(ExplanationInline inline) => inline switch
    {
        PlainText plain => plain.Text,
        InlineCode code => $"`{code.Code}`",
        Emphasis { Strong: true } emphasis => $"<b>{Say(emphasis.Inlines)}</b>",
        Emphasis emphasis => $"<i>{Say(emphasis.Inlines)}</i>",
        _ => inline.GetType().Name,
    };
}
