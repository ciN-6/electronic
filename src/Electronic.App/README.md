# Electronic.App

The interface, and the executable.

**Goes here**

- The start: it loads the mods and tells which loaded and why the others did not, on the console and in `log.txt`.
- The window, the main menu, the screen that enables mods.
- The workbench: drawing, placing, wiring, selection, zoom, net trace, probes.
- The drawers and their layout, the languages, the palettes.
- The rendering of explanations and figures.
- `lang/en.json`, the texts of the program, which those of the mods override.

The window shows one screen, the main menu (`MainMenuView`) or a playthrough (`PlaythroughView`), and can lay a message over it. A playthrough is the workbench under its power switch, with the Parts list beside it while the game mode sets no limit on parts. It is drawn by code (`Workbenches/`), in layers: the build, redrawn when it changes, and over it the light of the parts and the smoke of those burning out; the pointer goes to one gesture at a time, each a small object of `Workbenches/Gestures/` over the state they share (`WorkbenchState`): no view model holds them all. Colours are those of the Atelier palette (`Look/`). `--report-only` writes the report and opens no window, for CI and the tests that start the program.

Until a playthrough chooses its mods, every installed mod runs: the choice of ADR-0022 comes with stage 2. The data folder of the player is `electronic` in the application data folder of the system (`~/.config` on Linux, `%APPDATA%` on Windows); `mods/` in it is the player's mods folder. `--data <folder>` takes another one:

```
dotnet run --project src/Electronic.App -- --data <folder> --report-only
```

**Does not go here**

- The panels of the game: `mods/core/Core/Panels`.
- The rules of the build and the save: `Electronic.Host`.
