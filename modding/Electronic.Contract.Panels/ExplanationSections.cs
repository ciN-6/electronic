namespace Electronic.Contract.Panels;

/// <summary>
/// The Sections of an explanation that a panel keeps: each top-level <c>##</c> heading (not one inside a list item)
/// starts one, which the player opens and closes. A Section is known by its rank among those headings, from 0, never by
/// its title, which follows the language.
/// </summary>
/// <param name="Open">
/// The ranks of the Sections shown open; a rank the document does not have is ignored. Null when the player never opened
/// or closed a Section of it, so that the first is open; empty when all are closed.
/// </param>
/// <param name="Toggled">
/// Told each time the player opens or closes a Section, once it is shown so, with the ranks of all those now open,
/// sorted.
/// </param>
public sealed record ExplanationSections(IReadOnlyCollection<int>? Open, Action<IReadOnlyList<int>> Toggled);
