# Blueprints save the wiring, not the checking

A **blueprint** is a piece of a build saved to be placed again. The player selects a rectangle of a build exactly as for a circuit board (ADR-0008): every part whose pins all fall inside it comes along, a **breadboard** lying wholly inside it comes along with everything it holds, and instruments are left out. Wires that leave the rectangle are cut. The blueprint keeps positions, wires, control settings and the source and bytes of programmable chips; it is a fragment of the workbench file, without the run-time state a save leaves out (ADR-0005). Capturing one is free once its tech is unlocked.

Placing a blueprint is like paying someone to wire it. The player moves an outline over the workbench; it fits only where every hole it needs is free, and it can be moved but never rotated or mirrored, since turning a breadboard changes its rails and strips, and so the circuit. The parts come from the **inventory**, missing ones are bought in the same gesture, and the work costs a **labour fee** per part placed and per wire drawn, paid out of a positive balance like a better grade of equipment, since a blueprint is never needed. The work then takes a wait in proportion to the same count. The wait runs outside the simulation, in real time and in the background, as the fabrication of circuit boards does: the **simulation speed** does not shorten it, and it resumes when the career is loaded. The reserved area stays inert and cannot be edited meanwhile; the rest of the workbench can be used and switched on. Cancelling refunds everything. Once placed, the paste is an edit of the build like any other, and undoing it returns the parts and the fee.

A blueprint saves the wiring and nothing else. Each copy of a **product** placed from a blueprint still runs its own **trial**, and its wires are breadboard wires with the same parasitics. A **board design** is made from a blueprint and is what saves the checking and improves the circuit (ADR-0008). So the blueprint is the cheap step before the circuit board, and the circuit board's tech comes after it.

Blueprints are kept in **blueprint books**: a global book outside every career, and one per career, in its folder. A new blueprint goes into the career's book; either book can copy one into the other. A blueprint has a name and an optional description, can be renamed or deleted, but not edited: to change it, the player captures it again. It travels between games as a string: the JSON fragment, deflated, base64-encoded, behind a format version that goes through the same tested migrations as careers. A string from a newer format than the game knows is refused. Importing, browsing and copying a string never need the tech.

A blueprint may hold parts the career cannot use yet:

- A part whose **tech** is not unlocked is placed as a **pending part**: an outline that takes no part in the simulation, its wires connected and its pins floating. It does not stop the workbench from being switched on, so a blueprint pasted onto the main build can never block the record that would unlock it. The labour fee covers it at paste time; the part itself is installed on its own when its tech unlocks, taken from the inventory or bought, and that install is not an undoable edit. Until then it can be removed for free.
- A part from a **mod** the career does not run refuses the paste, and the making of a board design, with the list of missing mods. A paste never creates a **ghost part**: refusing loses nothing, and the blueprint stays in its book with the unknown identifiers kept.

Copying a design from one game into another, from the sandbox or from a string someone shared, skips what the game teaches. That is accepted: the blueprint is a late tech, its labour fee grows with the circuit, and records and trials still have to be earned in each career.

## Considered options

- **A ghost overlay the player wires by hand**: keeps the learning, but saves only the thinking, not the wiring the player pays to be spared.
- **Blueprint and board design as two outcomes of the same selection**: two formats for the same piece of build, and no step between wiring by hand and fabricating.
- **A paste that saves the trial too**: takes over the circuit board's reason to exist (ADR-0008).
- **Parts from locked techs as ghost parts**: a ghost part blocks the workbench from being switched on, so a blueprint pasted onto the main build could block the very record that unlocks its parts.
- **Parts from locked techs bought anyway**: turns the blueprint into a shortcut through the tech tree, not only through the wiring.
- **One global book only, or one per career only**: the global book carries designs from one game to the next, and the career's book keeps a game's own designs from crowding every other.
- **Instant placement**: simpler, but the fee alone did not make the work feel paid for.

## Consequences

- The blueprint string is public once players share it: its format is versioned and migrated like the career files.
- The workbench holds a new state, a placement in progress with its reserved area, saved with the career.
- Parts gain a pending state; the simulation leaves pending parts out as if their socket were empty, and the tech unlock installs them.
- Labour rates and the time per part and per wire are data, moddable like prices; their values are balancing.
- No build is copied between careers or between the sandbox and a career except through a blueprint.
