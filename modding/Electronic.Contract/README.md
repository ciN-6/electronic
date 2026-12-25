# Electronic.Contract

The host's contract: the public types that a mod is written against.

**Goes here**

- What a part, a game mode and a run observer are.
- `Chips/`: how a chip declares, reads and drives its pins.
- `Electrical/`: what a part is to the circuit, in data.
- Extension points, commands, saved state, figure kinds, named values, palettes.
- `IPainter`, which draws a part.

**Does not go here**

- The types of panels, which need Avalonia: `Electronic.Contract.Panels`.
- Validations, techs, money: `mods/core/Core.Contract`.
- Any reference to another project.
