# Circuit boards come from a breadboard selection, with no routing editor

The player never draws a printed circuit. They select a rectangle of their build, across one or more **breadboards**, save it as a **blueprint**, and turn a blueprint of what works there into a **board design** (ADR-0009). Every part whose pins all fall inside the rectangle comes along. Every net that leaves it becomes a pin of the board's connector. Instruments and off-board parts are left out. The original stays on the breadboard, untouched.

The board's nets are exactly those of the selection; only their conductors change. Each net's trace length is estimated from where its parts stood on the breadboard, as the shortest straight-line path joining its pins. The board's **grade** (number of layers, ground plane) sets the parasitics of those traces, through the conductor kinds of ADR-0002. At a few MHz with HC logic, every trace on a hand-sized board is short enough to stay a lumped RLC. What the player can see is the ground plane and how close parts sit to one another, decoupling capacitors above all. How a trace winds between them hardly matters. So the electrical lesson survives without a router: placement still counts, and a better board grade is a real step up.

A **circuit board** is one part in the build: a module with a connector, simulated in full inside. Programmable chips sit in sockets and can still go to the programmer; the other parts are soldered, and one that burns out is repaired for the price of the part. The board design is kept in the career, with the contents of its programmable chips. Making a design costs a fixed fee. Each board then costs its own price, parts included, and a change to the circuit is a new design. Fabrication takes a short wait, under a minute, that runs in the background and resumes when the career is loaded, since nothing moves while the game is closed (ADR-0003). It is not an edit of the build and is not undone.

A product whose build is a single circuit board can be delivered in N copies once one copy has completed its trial, each extra copy paid at the board's price. The simulation is deterministic, so identical designs behave identically. This is how the board makes a design duplicable, as ADR-0003 promised. A build with loose wiring around the board is still rebuilt by hand.

## Considered options

- **A routing editor on the desktop**, like real PCB software: closest to real practice, but a large tool to write. The player would redraw a circuit that already works, and the board would only be simulated once fabricated.
- **Drawing traces directly on the workbench**: no separate tool, but still a full layout editor, and design-rule checks the game would have to explain.
- **An auto-router with real geometry**: costly to write, for trace shapes the player would never look at and that barely change the electrical result at these speeds.
- **Copying the breadboard's wires as traces of the same length**: no electrical gain, so the board would only duplicate and never improve a circuit.
- **Every copy runs its own trial**: it saves the wiring but not the checking, and gives up the duplication ADR-0003 promised.

## Consequences

- The workbench file stores breadboards as ordinary parts with positions, and a circuit board as a part that refers to its board design and keeps its own chip contents and burnt parts.
- Board designs live in the career. A design that holds a part whose mod is missing stays, inert, and cannot be fabricated (ADR-0006).
- Board grades and trace conductor kinds are mod content like any other.
- A board design is made from a blueprint and keeps its own copy of it, with no link back: the blueprint book can change without touching the career's designs (ADR-0009).
