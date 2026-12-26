# The desktop is panels in drawers around the workbench, and the layout is saved with the career

The **desktop** is not a screen of its own. Inside a career there is one screen: the workbench in the centre, a fixed top bar (power, "replay the same seed", money), and four **drawers**, one on each edge, left, right, top and bottom. Every panel of the desktop (Editor, Console, Tech, Tech tree, Shop, Inventory, and later orders and mods) and every enlarged face of an instrument is a tab in one drawer. A drawer shows one tab at a time; it folds away and can be resized, and the player drags a tab from one drawer to another, as in a code editor. Going to another workbench changes the centre and nothing else.

The steps the game teaches cross the two worlds constantly: wiring the Arduino while its log scrolls in the Console, writing a ROM in the Editor, moving the chip to the programmer and back, switching on and watching the LEDs. With the desktop as a place apart, each of these gestures would change screen. With drawers, the workbench stays in sight and each player puts what they watch where it suits them.

The layout (each panel's drawer, the active tab, folded or open, sizes) is part of the **career** and saved in `career.json`. Each career keeps its own arrangement, and a new career starts from the default one.

## Panels come from mods

Added for V2, where a **playthrough** replaces the career of this text. ADR-0027 says what a mod gives and `Docs/Spec/v2.md` gives the form.

- **The layout is in the playthrough's file**, not in `career.json`: the field `layout`, which keeps the place of a panel no mod brings. The Zoom of a panel and panels with several copies are not built yet.
- **Money is in the Shop, not in the top bar**: the program knows nothing of it.
- **The program owns the arrangement and knows no panel.** Drawers, tab groups, sizes, Zoom, the View menu and the save of all this are its own; the panels of the game come from `core`.
- **A panel says whether the playthrough has it**, from the state of the game: the Editor once its tech is unlocked, the face of an Arduino while one is placed. Nothing of this is saved. A panel that is no longer there loses its tab and keeps its place.
- **The View menu switches a panel on and off.** Choosing a panel that is open closes it; V1 highlighted its tab.
- **A panel may have several copies**, one for each thing it shows, such as the Datasheet of each part. Each is a tab like any other, so several are in sight at once, and they share one Zoom. The program gives such a panel a menu of its own beside the View menu, with the title and the lines its mod provides. A new copy opens in the tab group of the last one opened, and the player drags it beside another.

## Considered options

- **Two screens, the workbench and the desktop, swapped by a key**: keeps the desktop a place apart, as first written, but every round trip between the Editor, the programmer and the workbench changes screen, and the Console cannot be watched while wiring.
- **The desktop as a monitor beside the workbench, always visible**: everything in sight, but the workbench loses a third of the screen for good, and the arrangement is fixed.
- **The workbench full screen, desktop apps as overlays on keys**: the workbench keeps all the room, but each overlay hides it, and the arrangement is fixed too.
- **Several stacked groups of tabs in a drawer**: more panels in sight at once, a bigger model to build and save. Not in the first milestone; the model of tabs in drawers stays the same when it comes. Refined by ADR-0015.
- **The rules open a panel with an order**, instead of the panel reading the state: what was opened would have to be saved, and could disagree with the unlocked techs.
- **Copies side by side as they open**: two are in sight at once without a gesture, but a third leaves each too narrow to read.
- **The layout as a player setting, shared by every career**: kept out of the save format, but the author wants each career to keep its own arrangement.

## Consequences

- `career.json` carries the layout: panels need stable ids, and renaming or removing a panel ships with a migration like any change to the save format (ADR-0005).
- A panel id the game no longer knows (a mod removed, a panel retired) shows no tab and never stops a playthrough from loading. Its place stays in the save, so that it comes back with its mod (ADR-0022); V1 dropped it.
- A panel appears only once it says the playthrough has it, in its default drawer unless the player has already moved it there or elsewhere. It appears on its own the first time only: the player can close it from its tab and reopen it from the View menu, and the career keeps the panels closed (in `career.json`, with no migration: a file without them closes none).
- The `ShellViewModel` no longer swaps a Workbench screen and a Desktop screen; the drawers' state is a plain view model in `RetroComputer.Presentation`, tested without a window.

Amended in [Le contrat des panneaux](https://github.com/ciN-6/electronic/issues/16).
