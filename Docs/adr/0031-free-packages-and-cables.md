# A mod places the pins and holes of its part, and a wire is a cable of one conductor

The host plugs parts together, so it has to know where their pins and holes are. Until now a part had either pins or holes, and a wire had one conductor. A powered breadboard needs holes and a supply, an oscilloscope pins on a front of its own, and an LCD a cable.

- **A `free` package has its pins and its holes wherever the mod puts them.** It replaces `board`. The packages that take one line to write, `dip`, `module`, `two-lead` and `wire`, stay.
- **Holes may be joined to a pin of their own part.** The engine sees only pins, so nothing changes in it: a supply between two pins feeds the rails joined to them.
- **A part with a free package plugs into another only if its mod says so, and never when it has holes.** Nothing is held on two levels.
- **A wire is a cable of one conductor**, as in V1 (its ADR-0012): conductor *i* joins plug *i* of one end to plug *i* of the other, each in its own net.
- **The mod says, for each end, whether its plugs are in a row or apart.** In V1 every end was a row, and the probe had a gesture of its own.
- **The host draws a cable**, in the colours and the thickness the mod gives.
- **Only what a part is plugged in by makes its shape.** An update that changes the body of a part, or the places of pins that plug into nothing, makes no ghost part.

## Considered options

- **`free` beside `board`**: two ways to write nearly the same breadboard.
- **Everything `free`**: one rule, but every chip would place its 28 or 40 pins by hand.
- **Supplies and elements that name holes**: the whole electrical contract would change, where joining holes to a pin changes none of it.
- **Parts with holes that plug into others**: the host would have to follow several levels when a part moves, and forbid loops. None of V1's 11 techs needs it.
- **Ends always in a row, as in V1**: the probe would be two wires that nothing says belong together.
- **Ends always apart**: a cable of 8 would take 16 gestures.
- **A cable drawn by its mod**: the drawing could leave the path that the host uses for clicks and lengths.
- **Any change of a part makes a ghost part**: moving one pin of the LCD slightly on its drawing would block every build that has one.

## Consequences

- The ends of a placed wire become lists of plugs in the save, for a single conductor too.
- A part with 28 holes joined to nothing is enough to hold a chip to be programmed. It was tried with a test mod ([branch `prototype/98-programmer-with-holes`](https://github.com/ciN-6/electronic/tree/prototype/98-programmer-with-holes)): the chip plants, follows the programmer when it moves, goes back to the breadboard, and is refused the wrong way round. Writing it was not tried, since kept data is not built. Decided in [Essai : le programmateur en trous](https://github.com/ciN-6/electronic/issues/98).
- A chip held there is out of the circuit because nothing feeds it, not by a rule: with supply wires left on its own pins it still runs, as a real one would.
- Whether a cable is enough for a probe is still to be tried: [Essai : la sonde en câble](https://github.com/ciN-6/electronic/issues/99).

Decided in [Boîtier libre et câble](https://github.com/ciN-6/electronic/issues/91).
