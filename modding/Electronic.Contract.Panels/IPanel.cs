using Avalonia.Controls;

namespace Electronic.Contract.Panels;

/// <summary>
/// A panel of the desktop. It shows the state and sends commands: it changes and saves nothing itself (ADR-0027). One
/// instance is made when the mod loads and serves every playthrough, so it keeps nothing of one.
/// </summary>
public interface IPanel
{
    /// <summary>The key of the text on its tab and in the View menu.</summary>
    string TitleKey { get; }

    /// <summary>The drawer it first appears in.</summary>
    DrawerSide DefaultDrawer { get; }

    /// <summary>
    /// Whether the playthrough has it now, asked each time the state changes. One that is not there loses its tab and
    /// keeps its place; one that appears does so by itself unless the player had closed it.
    /// </summary>
    bool IsAvailable(IPlaythroughState state);

    /// <summary>
    /// Whether its view scrolls what needs to by itself, such as a list under a header that stays in sight. The program
    /// then gives it the height of the drawer and does not scroll it.
    /// </summary>
    bool ScrollsItself => false;

    /// <summary>
    /// Makes its control, the first time it is shown. The program keeps it until the playthrough closes, closed or not,
    /// and, unless it <see cref="ScrollsItself"/>, scrolls it from top to bottom when the drawer is too short.
    /// </summary>
    Control CreateView(IPanelContext context);
}
