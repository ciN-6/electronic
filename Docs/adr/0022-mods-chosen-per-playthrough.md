# Each playthrough chooses its mods, and they load when it opens

A mod can change prices, techs and the shape of a part, so trying one in a playthrough must not touch the others. Each **playthrough** keeps the list of its mods, with their versions, in its save. This keeps the rule of ADR-0006 and refines when the program restarts.

- **Mods load when a playthrough opens.** The main menu reads the manifests and the palettes of the installed mods and runs no mod code. The first playthrough opened never restarts the program. Opening another whose mods differ from those loaded does, straight into that playthrough and without asking: the one before is already saved.
- **A new playthrough starts from a list to tick.** The mods shipped with the program are ticked, the others are not. Ticking a mod ticks those it depends on; unticking one unticks those that depend on it.
- **A missing or refused mod asks the player.** A message names it, and the player opens the playthrough all the same or cancels. Opened, its parts are **ghost parts** and its state is written back unchanged. The list still names it, so everything comes back with it. If it provides the **game mode**, the playthrough does not open.
- **A change of version is judged on the state.** A newer mod migrates its own state, without a question. An older one goes on if it can read the version of its state, and otherwise counts as missing, so that it never overwrites what it does not understand.
- **The list of a saved playthrough can change**, from the main menu while it is closed. A mod taken out leaves its parts and its state behind, as a missing one does, but the playthrough no longer asks for it. The mod of the game mode, and those it depends on, cannot be taken out.
- **The program keeps one copy of the file** before it opens a playthrough with other mods or other versions than those it was saved with. It is a rescue, not a save to go back to (ADR-0005): the menu never offers it.

## Considered options

- **One list for the whole program**: simpler, but enabling a mod would touch every playthrough, and one could open without the mods it was played with. It would not avoid the restart, since assemblies are never unloaded (ADR-0006).
- **Loading at launch, with the mods of the last playthrough**: opening another could restart at once, and a mod that hangs would block the main menu.
- **Every installed mod ticked, or the choices of the last playthrough**: a mod runs in full trust, so it runs only where the player ticked it.
- **Refusing to open when any mod is missing**: safe, but one lost mod would lock the whole playthrough.
- **Opening with no message**: the player would find ghost parts without knowing why.
- **A list fixed at creation, or one that only grows**: the state and the parts of a missing mod are kept anyway, so taking one out costs nothing more.

## Consequences

- The program tells the mods it ships by where they are installed, never by an id: it knows no mod.
- The main menu offers the game modes and names that of a saved playthrough without running a mod, so a mod declares its game modes, id and name, in data the program reads beside the manifest or in it. A new playthrough asks for its game mode after its mods, and only when they bring several.
- A dependency can be missing without its dependents being so: they are refused with it, and the message names them all.
- Whether a mod can read a state must be known before it is given that state: the contract has to say which versions it reads.
- A ghost part whose mod was taken out can only be removed, or brought back by putting the mod in the list again.
- The first slice has the list to tick, the mods in the save, the message and the restart. Changing the list of a saved playthrough and the rescue copy come after it.

Decided in [Les mods se choisissent-ils par partie ou pour tout le programme ?](https://github.com/ciN-6/electronic/issues/13).
