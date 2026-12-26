using System.Globalization;
using System.Text;
using Electronic.Contract;
using Markdig;
using Md = Markdig.Syntax;
using MdInlines = Markdig.Syntax.Inlines;
using MdTables = Markdig.Extensions.Tables;

namespace Electronic.App.Explanations;

/// <summary>
/// Reads an explanation's Markdown: CommonMark with pipe tables, of which the allowed subset is kept and the rest said
/// where it is written. A text may come from any mod: nothing in it makes the program fail.
/// </summary>
/// <remarks>Brought over from ExplanationReader.cs in V1 (6502-builder, c25b817), without figures or named values.</remarks>
internal sealed class ExplanationReader
{
    private const string PartScheme = "part:";
    private const string PinScheme = "pin:";

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UsePreciseSourceLocation()
        .Build();

    // How many pins a part has; null for one nobody brings.
    private readonly Func<string, int?> _pins;

    private ExplanationReader(Func<string, int?> pins) => _pins = pins;

    public static ExplanationDocument Read(string markdown, Func<string, int?> pins) =>
        new(new ExplanationReader(pins).Blocks(Markdown.Parse(markdown, Pipeline)));

    private List<ExplanationBlock> Blocks(Md.ContainerBlock container)
    {
        var blocks = new List<ExplanationBlock>();
        foreach (var block in container)
        {
            if (Block(block) is { } read)
                blocks.Add(read);
        }

        return blocks;
    }

    private ExplanationBlock? Block(Md.Block block) => block switch
    {
        Md.HeadingBlock { IsSetext: false, Level: <= 2 } heading => new Heading(heading.Level, Inlines(heading.Inline)),
        Md.HeadingBlock => new Unreadable(Why("app.explanation-heading", block)),
        Md.ParagraphBlock paragraph => new Paragraph(Inlines(paragraph.Inline)),
        // The lines of a listing end the same way whatever the file of the mod uses.
        // A fence with a language names a figure or a kind of code the program does not draw.
        Md.FencedCodeBlock fenced => string.IsNullOrEmpty(fenced.Info)
            ? new CodeListing(fenced.Lines.ToString().ReplaceLineEndings("\n"))
            : new Unreadable(Why("app.explanation-figure", block, MessageArgument.Raw("name", fenced.Info))),
        Md.ListBlock list => List(list),
        MdTables.Table table => Table(table),
        Md.HtmlBlock => new Unreadable(Why("app.explanation-html", block)),
        Md.LinkReferenceDefinitionGroup or Md.BlankLineBlock => null,
        _ => new Unreadable(Why("app.explanation-block", block)),
    };

    private ExplanationList List(Md.ListBlock list)
    {
        var start = list.IsOrdered
            && int.TryParse(list.OrderedStart, NumberStyles.None, CultureInfo.InvariantCulture, out var ordered) ? ordered : 1;
        return new(list.IsOrdered, start, [.. list.Select(item => Blocks((Md.ContainerBlock)item))]);
    }

    private Table Table(MdTables.Table table)
    {
        var alignments = table.ColumnDefinitions
            .Select(column => column.Alignment switch
            {
                MdTables.TableColumnAlign.Center => ColumnAlignment.Centre,
                MdTables.TableColumnAlign.Right => ColumnAlignment.Right,
                _ => ColumnAlignment.Left,
            })
            .ToList();
        List<TableRow> rows =
        [
            .. table.OfType<MdTables.TableRow>().Select(row => new TableRow(row.IsHeader,
                [.. row.OfType<MdTables.TableCell>().Select(cell =>
                    (IReadOnlyList<ExplanationInline>)[.. cell.OfType<Md.ParagraphBlock>().SelectMany(paragraph => Inlines(paragraph.Inline))])])),
        ];
        return new(alignments, rows);
    }

    private List<ExplanationInline> Inlines(MdInlines.ContainerInline? container)
    {
        var inlines = new List<ExplanationInline>();
        var text = new StringBuilder();
        for (var inline = container?.FirstChild; inline is not null; inline = inline.NextSibling)
        {
            switch (inline)
            {
                case MdInlines.LiteralInline literal:
                    text.Append(literal.Content.AsSpan());
                    continue;
                case MdInlines.HtmlEntityInline entity:
                    text.Append(entity.Transcoded.AsSpan());
                    continue;
                case MdInlines.LineBreakInline { IsHard: false }:
                    text.Append(' ');
                    continue;
            }

            Flush();
            switch (inline)
            {
                case MdInlines.LineBreakInline:
                    inlines.Add(new LineBreak());
                    break;
                case MdInlines.EmphasisInline { DelimiterCount: 1 or 2 } emphasis:
                    inlines.Add(new Emphasis(emphasis.DelimiterCount == 2, Inlines(emphasis)));
                    break;
                case MdInlines.CodeInline code:
                    inlines.Add(new InlineCode(code.Content));
                    break;
                case MdInlines.LinkInline { IsImage: true }:
                    inlines.Add(new UnreadableInline(Why("app.explanation-image", inline)));
                    break;
                case MdInlines.LinkInline { IsAutoLink: false } link:
                    Link(link, inlines);
                    break;
                case MdInlines.LinkInline or MdInlines.AutolinkInline:
                    inlines.Add(new UnreadableInline(Why("app.explanation-link", inline)));
                    break;
                case MdInlines.HtmlInline:
                    inlines.Add(new UnreadableInline(Why("app.explanation-html", inline)));
                    break;
                default:
                    inlines.Add(new UnreadableInline(Why("app.explanation-block", inline)));
                    break;
            }
        }

        Flush();
        return inlines;

        void Flush()
        {
            if (text.Length > 0)
                inlines.Add(new PlainText(text.ToString()));
            text.Clear();
        }
    }

    // A link that leads nowhere keeps its words, followed by why.
    private void Link(MdInlines.LinkInline link, List<ExplanationInline> inlines)
    {
        var url = link.Url ?? "";
        var words = Inlines(link);
        Message wrong;
        if (url.StartsWith(PartScheme, StringComparison.Ordinal))
        {
            var id = url[PartScheme.Length..];
            if (_pins(id) is not null)
            {
                inlines.Add(new Reference(new(id), words));
                return;
            }

            wrong = Why("app.explanation-part", link, MessageArgument.Raw("part", id));
        }
        else if (url.StartsWith(PinScheme, StringComparison.Ordinal))
        {
            var target = url[PinScheme.Length..];
            var slash = target.LastIndexOf('/');
            var id = slash < 0 ? target : target[..slash];
            var count = _pins(id);
            if (slash >= 0 && count is { } pins
                && int.TryParse(target.AsSpan(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var pin)
                && pin >= 1 && pin <= pins)
            {
                inlines.Add(new Reference(new(id, pin), words));
                return;
            }

            wrong = count is null
                ? Why("app.explanation-part", link, MessageArgument.Raw("part", id))
                : Why("app.explanation-pin", link, MessageArgument.Raw("link", url));
        }
        else
        {
            wrong = Why("app.explanation-link", link);
        }

        inlines.AddRange(words);
        inlines.Add(new UnreadableInline(wrong));
    }

    private static Message Why(string key, Md.MarkdownObject where, params MessageArgument[] arguments) =>
        new(key, [MessageArgument.Number("line", where.Line + 1), .. arguments]);
}
