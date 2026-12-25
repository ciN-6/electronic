# core

The game. It is a mod like any other.

**Goes here**

- `mod.json`, its manifest, and `lang/`, its texts.
- `Core.Contract`, its public side, and `Core`, its private side.

**Does not go here**

- Code: it goes into one of the two projects.
- A build file of its own: `../ShippedMods.targets` lists `core` among the mods that ship, and `../InstallMods.targets` copies it beside the program.
