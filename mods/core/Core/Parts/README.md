# Parts

Every part, breadboards and wires included, each in its own folder with its classes and its data. There are nine:

| Folder | Parts |
|---|---|
| `Breadboard/` | `breadboard` |
| `ClockModule/` | `clock-module` |
| `Led/` | `led-red` |
| `PowerModule/` | `power-module` |
| `PushButton/` | `push-button` |
| `Resistor/` | `resistor-220`, `resistor-1k` |
| `W65C02S/` | `w65c02s` |
| `Wire/` | `wire` |

**Goes here**

- One folder for each part, and nothing beside them but this file. Parts that differ only by a value or a colour, such as the resistors, share a folder.
- In the folder of a part: its data, `<id>.part.json`, and its classes, in the namespace of the folder. A part has a class where it draws over its package or has a chip; a wire has none.
- The face of an instrument.
- With a processor's part: its opcode table and its assembler.

**Does not go here**

- The name of a part and its other texts: `../../lang/`.
- Panels, the Editor and the Opcode sheet included: `Panels`.
