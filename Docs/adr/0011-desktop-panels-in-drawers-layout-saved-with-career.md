# The desktop is panels in drawers around the workbench, and the layout is saved with the career

The **desktop** is not a screen of its own. Inside a career there is one screen: the workbench in the centre, a fixed top bar (power, "replay the same seed", money), and four **drawers**, one on each edge, left, right, top and bottom. Every panel of the desktop (Editor, Console, Tech, Tech tree, Shop, Inventory, and later orders and mods) and every enlarged face of an instrument is a tab in one drawer. A drawer shows one tab at a time; it folds away and can be resized, and the player drags a tab from one drawer to another, as in a code editor. Going to another workbench changes the centre and nothing else.

The steps the game teaches cross the two worlds constantly: wiring the Arduino while its log scrolls in the Console, writing a ROM in the Editor, moving the chip to the programmer and back, switching on and watching the LEDs. With the desktop as a place apart, each of these gestures would change screen. With drawers, the workbench stays in sight and each player puts what they watch where it suits them.

The layout (each panel's drawer, the active tab, folded or open, sizes) is part of the **career** and saved in `career.json`. Each career keeps its own arrangement, and a new career starts from the default one.

## Considered options

- **Two screens, the workbench and the desktop, swapped by a key**: keeps the desktop a place apart, as first written, but every round trip between the Editor, the programmer and the workbench changes screen, and the Console cannot be watched while wiring.
- **The desktop as a monitor beside the workbench, always visible**: everything in sight, but the workbench loses a third of the screen for good, and the arrangement is fixed.
- **The workbench full screen, desktop apps as overlays on keys**: the workbench keeps all the room, but each overlay hides it, and the arrangement is fixed too.
- **Several stacked groups of tabs in a drawer**: more panels in sight at once, a bigger model to build and save. Not in the first milestone; the model of tabs in drawers stays the same when it comes. Refined by ADR-0015.
- **The layout as a player setting, shared by every career**: kept out of the save format, but the author wants each career to keep its own arrangement.

## Consequences

- `career.json` carries the layout: panels need stable ids, and renaming or removing a panel ships with a migration like any change to the save format (ADR-0005).
- A panel id the game no longer knows (a mod removed, a panel retired) is dropped on load and the default arrangement fills the gap; it never stops a career from loading.
- A panel appears only once a tech opens it or a part makes it useful, in its default drawer unless the player has already moved it there or elsewhere. It appears on its own the first time only: the player can close it from its tab and reopen it from the View menu, and the career keeps the panels closed (in `career.json`, with no migration: a file without them closes none).
- The `ShellViewModel` no longer swaps a Workbench screen and a Desktop screen; the drawers' state is a plain view model in `RetroComputer.Presentation`, tested without a window.
