# Electronic.Host

The host: it loads the mods and owns the build, the logic thread and the save.

**Goes here**

- The mod loader: manifests, dependencies, load order, extension points, overrides.
- The catalog of the installed mods, read without running their code.
- The host's own points, and the readers of the data in `parts/` and `modes/`.
- `Builds/`: the workbench, its placement rules, the build at one moment and the circuit it makes. `Logic/`: the loop,
  the run while the power is on, the thread and what passes between them and the view.
- `Playthrough`: the parts, the game mode and the build that one game is made of.
- `PlaythroughOpener`: makes and opens the playthroughs, loads their mods and says what to ask the player.
- `Saves/`: the file of a playthrough, strict, and the folder that holds them: lock, writing, recovery from the `.bak`.
- The build, its undo steps, and its translation into the circuit that the engine runs.
- The logic thread: command queue, snapshots, events, simulation speed.
- The save: files, versions, migrations.
- The default game mode, used when no mod brings one.
- What the mods of a playthrough share of it (`PlaythroughHub`): their commands, published states, announcements and run watches.
- The layout of the drawers as the save holds it.

**Does not go here**

- Windows, views and view models: `Electronic.App`.
- The solver and the event queue: `Electronic.Simulation`.
- Avalonia.
