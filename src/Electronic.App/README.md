# Electronic.App

The interface, and the executable.

**Goes here**

- The start, and what it says of the mods loaded, and why the others did not, on the console and in `log.txt`.
- The window, the main menu, the screen that enables mods, and the way from one to a playthrough and back.
- The workbench: drawing, placing, wiring, selection, zoom, net trace, probes.
- The drawers and their layout, the languages, the palettes.
- What happened, and what the mods announce, said over the workbench.
- The rendering of explanations and figures.
- `lang/en.json`, the texts of the program, which those of the mods override.

The window shows one screen, the main menu (`MainMenuView`) or a playthrough (`PlaythroughView`), and can lay a message over it. A playthrough is the workbench under its power switch, with the Parts list beside it while the game mode sets no limit on parts. It is drawn by code (`Workbenches/`), in layers: the build, redrawn when it changes, and over it the light of the parts and the smoke of those burning out; the pointer goes to one gesture at a time, each a small object of `Workbenches/Gestures/` over the state they share (`WorkbenchState`): no view model holds them all. Colours are those of the Atelier palette (`Look/`). `--report-only` loads every mod, writes the report and opens no window, for CI and the tests that start the program.

The panels the mods give at `PanelPoints.Panels`, which `AppRegistration` opens, sit in the four drawers around the workbench (`Drawers/`: a plain model of where each sits, and the view of it, whose arrangement is kept in the save). `Panels/` gives each view its context and shows in its tab what one throws; what reaches the dispatcher is blamed on the panel the input was on, else by the assemblies of the stack trace (`PanelBlame`).

`Navigator` takes the window from the menu to a playthrough and back. No mod loads before a playthrough opens, and only its own do (ADR-0022): when others are already loaded, the program starts again with `--open <id>`, and `--accept <mods>` for those the player said to open without. A ghost part or wire is drawn from its saved shape alone (`GhostPainter`).

The data folder of the player is `electronic` in the application data folder of the system (`~/.config` on Linux, `%APPDATA%` on Windows); `mods/` in it is the player's mods folder. `--data <folder>` takes another one:

```
dotnet run --project src/Electronic.App -- --data <folder> --report-only
```

**Does not go here**

- The panels of the game: `mods/core/Core/Panels`.
- The rules of the build and the save: `Electronic.Host`.
