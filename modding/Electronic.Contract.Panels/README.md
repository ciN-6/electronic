# Electronic.Contract.Panels

The host's contract for panels, apart so that a mod with only parts never references Avalonia.

**Goes here**

- What a panel is: title key, default drawer, when it is there and its view; its id is that of its item at `PanelPoints.Panels`.
- What the program gives it: `IPanelContext` (state, commands, texts, drawing of a part, explanation laid out, the Sections the player opens in it and the part its links point at, hand, workbench) and the roles of the palette.
- What draws the figures of an explanation (not built yet).

**Does not go here**

- A given panel: `mods/core/Core/Panels`.
- Anything that does without Avalonia: `Electronic.Contract`.
