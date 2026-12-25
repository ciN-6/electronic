# A career is saved with its builds powered off

Quitting the game cuts the power. A **career** is saved as what the player placed and wrote, never as the running state of the simulation: parts with their grade and control values, wires, burnt-out parts, the source and bytes of every programmable chip and the contents of non-volatile chips such as an EEPROM, plus the last **seed** of each workbench so a run can still be replayed. When the career is loaded every workbench is switched off; the contents of RAM, the CPU's registers, voltages, temperatures and the current **trial** are gone, as they would be on a real bench.

The rules state (records, unlocked techs, money, inventory, bought grades of equipment, open orders) is saved beside the builds. Saving happens every few minutes (a setting, two by default), on quitting and when a tech unlocks; a crash can lose those few minutes, records included. There is no manual save and no going back to an earlier point; undo covers edits to the build during a session only (while one career stays open), and it never repairs a burnt part: replacing one always means another copy.

## One file, and the state of the mods

Added for V2, where a **playthrough** replaces the career of this text and mods bring the parts and the rules. `Docs/Spec/v2.md` gives the form of the file.

- **A playthrough is one file.** The host writes the builds, the layout and the list of mods; each mod's state is a block of its own, with the version of the mod that wrote it, that the host never reads.
- **The file says which mods brought or changed each part, and which brought the game mode**, since an id no longer does (ADR-0006), and keeps the names of the mods, so that a message can name one that is gone.
- **It also keeps the shape of each part it uses**, so that a **ghost part** can be drawn, with its holes and its wires, without its mod.
- **A placed part belongs to the mods it was placed with.** When one that brought it or changed it is missing, it becomes a ghost part, even if another mod brings a part with the same id and shape. What stands on the workbench is never swapped for something else.
- **The player names each playthrough.** They keep several, with different mods, and a number would not tell them apart.
- **The last good file is never at risk.** A save is written beside it, then takes its place, and the one before is kept. That one is opened only when the last cannot be read, and the player is told: it is a repair, not a way back.

## Considered options

- **Another part with the same id and shape takes the place of one whose mod is missing**: the build would still run, but with a part the player did not place. Refused by the author.
- **A digest of the shape**, as in V1: shorter, and enough to see that a part has changed, but a missing breadboard could not be drawn, nor the wires in its holes.
- **One file for the rules and one for each workbench**, as in V1: a crash between two writes could leave them from two different saves, such as a part both placed and in the inventory.
- **Playthroughs known by a number and a date**, as in V1: nothing to type, but the player has to open one to recognise it.
- **A full snapshot of the simulation**, resuming to the nanosecond: the save format would follow the simulator's internals, which will keep changing, and every change would need a migration. It would also let a run carry on across a closed game, which ADR-0003 rules out.
- **Saving after every action**: no loss on a crash, but a write for every wire placed; the periodic save is lighter and what it can lose is earned again by running the build.
- **A burnt part clears the undo**, so it can never be taken back: chosen first, then dropped, since undo never brings a burnt part back intact anyway (burning out is not an undo step and the part stays burnt), so the player loses nothing by keeping the rest of the session's steps.
- **Manual saves to go back to**: reloading would only serve to undo a burnt part or a bad purchase, which would empty money of its meaning.

## Consequences

- The save format describes the build as placed, so it stays small, readable and stable across versions of the simulator; each file carries a schema version and old files are migrated, never written back by an older game.
- Powering up after loading takes a new seed, like any power-up; the saved seed only serves "replay the same seed".
- Killing the process can roll back up to the save interval, for instance a part that burnt; in a single-player game this is accepted.
- A mod that only changed the price of a part leaves ghost parts when it is taken out, and the workbench stays off until they are removed or the mod is back.
- A build with many different parts carries their shapes. Each is written once, whatever the number of copies.

Amended in [Le format de sauvegarde](https://github.com/ciN-6/electronic/issues/18).
