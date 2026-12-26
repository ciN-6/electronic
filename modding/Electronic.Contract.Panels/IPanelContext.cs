using Avalonia.Controls;
using Avalonia.Input;

namespace Electronic.Contract.Panels;

/// <summary>What the program gives the view of a panel. It is used on the UI thread only.</summary>
public interface IPanelContext
{
    /// <summary>The playthrough as last seen.</summary>
    IPlaythroughState State { get; }

    /// <summary>
    /// <see cref="State"/> changed. Raised only while the panel is shown, and once when it is shown again if something
    /// changed meanwhile.
    /// </summary>
    event Action? StateChanged;

    /// <summary>Sends a command to the mod that handles its type. The program shows the refusal of one.</summary>
    /// <param name="command">An immutable record.</param>
    void Send(object command);

    /// <summary>The text of a key, in the player's language.</summary>
    string Text(Message message);

    /// <summary>Everything the mods loaded at a point: parts, techs, validations.</summary>
    IReadOnlyList<ModItem<T>> Items<T>(ExtensionPoint<T> point);

    /// <summary>The program's drawing of a part, scaled to fit the control; empty for a part nobody brings.</summary>
    Control DrawPart(string partId);

    /// <summary>
    /// An explanation laid out for the player: a Markdown document of the mods, <c>lang/&lt;language&gt;/**/*.md</c>, asked
    /// for by its path without language and suffix, such as <c>techs/blink</c>. It holds headings, paragraphs, lists,
    /// tables, code, bold and italic, and links to a part (<c>part:&lt;id&gt;</c>) or one of its pins
    /// (<c>pin:&lt;id&gt;/&lt;number&gt;</c>), which point at it on the workbench. What it cannot show is said where it is
    /// written. Each top-level <c>##</c> heading starts a Section, which the player opens and closes; what precedes the
    /// first one is always shown. The first Section is open, and nothing is kept. A new control at each call.
    /// </summary>
    Control Explanation(string document);

    /// <summary>An explanation laid out, as above, with the Sections the panel keeps.</summary>
    /// <param name="document">The path of the document, without language and suffix.</param>
    /// <param name="sections">The Sections to show open, and whom to tell of each change.</param>
    Control Explanation(string document, ExplanationSections sections);

    /// <summary>The copy the player holds, to place on the workbench.</summary>
    PartCopy? InHand { get; }

    /// <summary><see cref="InHand"/> changed, raised as <see cref="StateChanged"/> is.</summary>
    event Action? HandChanged;

    /// <summary>
    /// Puts a copy in the player's hand. With the press that started it, the pointer is the program's from then on: a
    /// drag out of the panel places the copy on the workbench, and a release on the control pressed leaves it in hand,
    /// or puts it back if it already was. Without a press it is only taken.
    /// </summary>
    void TakeInHand(PartCopy copy, PointerPressedEventArgs? pressed = null);

    /// <summary>
    /// The id of the part a link of an explanation under the pointer names, placed or not; null while the pointer is on
    /// none. A panel that lists parts marks it, so that the player finds one still to place.
    /// </summary>
    string? PointedPart { get; }

    /// <summary><see cref="PointedPart"/> changed, raised as <see cref="StateChanged"/> is.</summary>
    event Action? PointedPartChanged;

    /// <summary>Brings a placed part to the middle of the workbench and outlines it until the player presses there.</summary>
    /// <param name="partId">The <see cref="BuiltPart.Id"/> of the part.</param>
    void ShowOnWorkbench(int partId);
}
