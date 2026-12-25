# Tab groups sit side by side along a drawer's edge, and the drawer still folds and resizes as a whole

ADR-0011 put every panel in a drawer that shows one tab at a time, and left "several groups of tabs in a drawer" for later. The steps the game teaches often need two panels of one drawer in sight together: the Console while the Programmer writes a chip, the Instruction panel beside the Tech tree. So a drawer now holds one or more **tab groups**, each showing one of its tabs, set side by side along the drawer's edge: across in the top and bottom drawers, stacked in the left and right ones.

The player makes a tab group by dropping a tab on an end of a drawer's open body; dropping it on a tab strip puts it in that group, as dropping on a drawer did before. A group with no tab left is gone and its neighbours take its room. The drawer stays the unit that folds and that the player resizes across its edge: folded, it shows the tabs of all its groups in one strip, with a separator between groups, and a click on a tab opens the whole drawer on it. Only the share of the drawer's length between groups is set per group, saved as proportions so it holds when the window changes size. No group gets narrower than a drawer's smallest size, and a drop that would make one is refused.

A panel not shown yet keeps its place in its group, as it kept its place in its drawer, so it appears where the player left it; a panel never placed goes to the end of the first group of its default drawer. A new career starts with one group per drawer.

## Considered options

- **Every tab of a drawer shown at once, no tab strip**: no grouping to learn, but a drawer of four panels becomes unreadable.
- **A nested grid of groups in a drawer, or the direction chosen by the player**: more arrangements, a tree of splits to build, save and resize, for little the steps of the game need.
- **Each group folding on its own**: finer control, but the drawer's toggle in the top bar no longer says what is shown, and the player can already move tabs away to hide a group.
- **Splitting only the bottom drawer**: the same model everywhere costs nothing more, and the right drawer gains as much.

## Consequences

- `DrawerState` holds a list of groups, each with its panel ids, active tab and share of the drawer, in place of one list and one active tab. No release is published yet, so `career.json` changes without a migration (AGENTS.md); from the first `v*` tag on, a change to this shape ships with one.
- `MovePanel` takes a target group, or a new group at one end of a drawer, in place of a drawer side alone.
- A panel id the game no longer knows is still dropped on load; a group left empty by it is dropped too.
