# A career is saved with its builds powered off

Quitting the game cuts the power. A **career** is saved as what the player placed and wrote, never as the running state of the simulation: parts with their grade and control values, wires, burnt-out parts, the source and bytes of every programmable chip and the contents of non-volatile chips such as an EEPROM, plus the last **seed** of each workbench so a run can still be replayed. When the career is loaded every workbench is switched off; the contents of RAM, the CPU's registers, voltages, temperatures and the current **trial** are gone, as they would be on a real bench.

The rules state (records, unlocked techs, money, inventory, bought grades of equipment, open orders) is saved beside the builds. Saving happens every few minutes (a setting, two by default), on quitting and when a tech unlocks; a crash can lose those few minutes, records included. There is no manual save and no going back to an earlier point; undo covers edits to the build during a session only (while one career stays open), and it never repairs a burnt part: replacing one always means another copy.

## Considered options

- **A full snapshot of the simulation**, resuming to the nanosecond: the save format would follow the simulator's internals, which will keep changing, and every change would need a migration. It would also let a run carry on across a closed game, which ADR-0003 rules out.
- **Saving after every action**: no loss on a crash, but a write for every wire placed; the periodic save is lighter and what it can lose is earned again by running the build.
- **A burnt part clears the undo**, so it can never be taken back: chosen first, then dropped, since undo never brings a burnt part back intact anyway (burning out is not an undo step and the part stays burnt), so the player loses nothing by keeping the rest of the session's steps.
- **Manual saves to go back to**: reloading would only serve to undo a burnt part or a bad purchase, which would empty money of its meaning.

## Consequences

- The save format describes the build as placed, so it stays small, readable and stable across versions of the simulator; each file carries a schema version and old files are migrated, never written back by an older game.
- Powering up after loading takes a new seed, like any power-up; the saved seed only serves "replay the same seed".
- Killing the process can roll back up to the save interval, for instance a part that burnt; in a single-player game this is accepted.
