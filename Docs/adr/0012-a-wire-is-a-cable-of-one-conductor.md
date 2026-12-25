# A wire is a cable of one conductor

A **cable** carries several conductors between two ends, conductor *i* joining plug *i* of one end to plug *i* of the other, each in its own net. Rather than add a package kind of its own, the wire package takes a number of conductors, 1 by default: `{"kind":"wire","conductors":8}`. A wire is then a cable of one conductor, and wires and cables share a single path through the contract, the rules, the save file and the view. Each end of a placed wire is a row of points, one per conductor, in a straight line one pin pitch apart on one holder (holes of one part, or pins of one part), with an **Orientation** of its own that says where its plug 1 lies. Ends are joined into nets at recompilation like any wire end, so the simulation loop does not change. A third-party mod gets cables of any width by setting one number (ADR-0006).

## Considered options

- **Three parts, two connectors and a cable between them**, as the original request described: a connector would have to plug onto another part's pins, which no part can do, the game would have to refuse joining connectors of different sizes, and laying one link would take three undo steps. Making each width its own part removes the size mismatch altogether.
- **A `cable` package kind beside `wire`**: two code paths for the same gesture of drawing a link between two ends, kept in step by hand.

## Consequences

- The contract goes up by one minor version (0.20 to 0.21 when it landed, other changes having taken the numbers first), since older readers do not know `conductors`.
- A placed wire's ends are rows of points with an orientation, also for a single conductor; the save format changes with no migration, as no `v*` release exists yet.
- Changing the number of conductors of a part changes its shape, so saved copies become ghost parts.
