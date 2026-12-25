# The rules layer owns the builds, and runs with the simulation on one logic thread

Replaced by ADR-0026. It describes V1.

A **build** is data the player edits: parts, wires, chip contents. It is saved, undone and checked against the inventory and money. It belongs to the rules layer (`RetroComputer.Game`), with the rest of the **career**. The simulation engine (`RetroComputer.Simulation`) never owns a build. It receives a circuit compiled from it and owns only what exists while the power is on: net levels, chip state, simulated time. When the player edits a build, the rules layer updates it, pushes the undo, breaks the **trial**, recompiles the circuit and hands it to the engine.

The rules and the simulation run on **one logic thread**. Validations watch the simulation for every work unit, and a change to the build breaks the trial at once, so they must not be split across threads. Everything the view asks, desktop actions included (buying, orders, the editor, the programmer), arrives as a command on the same queue and is applied between two slices of simulation. The view talks to that thread only through the three channels: commands, snapshot and events.

## Considered options

- **The simulation engine owns the build**, as in the view/logic prototype: one fewer layer, but the save would read the simulator, undo and money would live beside the nets, and the engine would carry the game's rules.
- **Rules on their own thread**, talking to a simulation thread: the desktop would stay responsive while a workbench runs flat out, but every work unit and every edit would cross a thread boundary, with locks or a second queue in between, and trials would race edits.

## Consequences

- The save format and undo stack read only the rules layer. The simulation is free to change its internals without a migration (see ADR-0005).
- The engine has no notion of money, techs or orders, and can be tested on circuits alone.
- A desktop action waits for the end of the current simulation slice. Slices are kept short in real time as well as in simulated time, so the wait goes unnoticed.
