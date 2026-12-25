# mods

The mods that ship with the program.

**Goes here**

- One folder for each mod, named after its id. There are two: `core`, the game, and `sandbox`, every part, free and without limit.
- `InstallMods.targets`, which builds mods and copies them beside a program or its tests.
- `ShippedMods.targets`, which lists the mods that ship; the program imports it.

**Does not go here**

- The test mods: `tests/mods`.
