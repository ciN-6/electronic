# Electronic.Contract

The host's contract: the public types that a mod is written against.

**Goes here**

- The class of a mod, the registry it fills and the items it checks.
- The readers that turn the data of an item into the item, and what they read it through.
- Messages: a key and typed arguments.
- What a part, a game mode and a run observer are.
- The context through which a mod takes part in a playthrough and announces what it did, what panels read of one, and
  the build as mods read it.
- `Chips/`: how a chip declares, reads and drives its pins.
- `Electrical/`: what a part is to the circuit, in data.
- Extension points, commands, saved state, figure kinds, named values, palettes.
- The extension points of the host and the data of their items: parts with their packages, grades and holes, game modes.
- The copies a game mode hands out and takes back, and how many are left.
- `IPainter`, which draws a part, what it paints with, and where a package puts its pins.

**Does not go here**

- The types of panels, which need Avalonia: `Electronic.Contract.Panels`.
- Validations, techs, money: `mods/core/Core.Contract`.
- Any reference to another project.
