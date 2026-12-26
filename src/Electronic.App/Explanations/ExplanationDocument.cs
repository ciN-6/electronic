using Electronic.Contract;

namespace Electronic.App.Explanations;

/// <summary>An explanation read from its Markdown into blocks and inlines, which the view only turns into controls.</summary>
/// <remarks>Brought over from ExplanationDocument.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed record ExplanationDocument(IReadOnlyList<ExplanationBlock> Blocks);

internal abstract record ExplanationBlock;

/// <summary><c># Title</c> (level 1) or <c>## Section</c> (level 2).</summary>
internal sealed record Heading(int Level, IReadOnlyList<ExplanationInline> Inlines) : ExplanationBlock;

internal sealed record Paragraph(IReadOnlyList<ExplanationInline> Inlines) : ExplanationBlock;

/// <summary>A fenced block of code, shown as written.</summary>
internal sealed record CodeListing(string Code) : ExplanationBlock;

/// <summary>A bulleted list, or a numbered one counting from <paramref name="Start"/>; each item is its blocks.</summary>
internal sealed record ExplanationList(bool Numbered, int Start, IReadOnlyList<IReadOnlyList<ExplanationBlock>> Items)
    : ExplanationBlock;

internal sealed record Table(IReadOnlyList<ColumnAlignment> Alignments, IReadOnlyList<TableRow> Rows) : ExplanationBlock;

internal sealed record TableRow(bool IsHeader, IReadOnlyList<IReadOnlyList<ExplanationInline>> Cells);

internal enum ColumnAlignment
{
    Left,
    Centre,
    Right,
}

/// <summary>A block that cannot be shown: why, where it would have been.</summary>
internal sealed record Unreadable(Message Why) : ExplanationBlock;

internal abstract record ExplanationInline;

internal sealed record PlainText(string Text) : ExplanationInline;

/// <summary>Italic (<c>*text*</c>) or bold (<c>**text**</c>).</summary>
internal sealed record Emphasis(bool Strong, IReadOnlyList<ExplanationInline> Inlines) : ExplanationInline;

internal sealed record InlineCode(string Code) : ExplanationInline;

/// <summary>A link to a part, <c>part:&lt;id&gt;</c>, or to one of its pins, <c>pin:&lt;id&gt;/&lt;number&gt;</c>.</summary>
internal sealed record Reference(ReferenceTarget Target, IReadOnlyList<ExplanationInline> Inlines) : ExplanationInline;

/// <param name="Pin">The pin's number, from 1, or null for the part itself.</param>
internal sealed record ReferenceTarget(string PartId, int? Pin = null);

/// <summary>A hard line break.</summary>
internal sealed record LineBreak : ExplanationInline;

/// <summary>Something of a line that cannot be shown: why, after what of it can.</summary>
internal sealed record UnreadableInline(Message Why) : ExplanationInline;
