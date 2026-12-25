# Electronic.Host

The host: it loads the mods and owns the build, the logic thread and the save.

**Goes here**

- The mod loader: manifests, dependencies, load order, extension points, overrides.
- The build, its undo steps, and its translation into the circuit that the engine runs.
- The logic thread: command queue, snapshots, events, simulation speed.
- The save: files, versions, migrations.
- The default game mode, used when no mod brings one.

**Does not go here**

- Windows, views and view models: `Electronic.App`.
- The solver and the event queue: `Electronic.Simulation`.
- Avalonia.
