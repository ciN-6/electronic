# The host owns the builds, the game mode owns the rules, on one logic thread

Replaces ADR-0007, where one rules layer owned the **builds**, the money and the inventory. In V2 the program knows no mod, so what the player builds and the rules they play by part ways.

- **The host owns the builds**: parts, wires, chip contents, undo steps, and the save.
- **The game mode owns the rules**: which parts there are, what is won, and whatever it needs for that. Money, the Shop and the inventory belong to the **Career**. Another mode may have none of them, such as a challenge that gives 3 LEDs and 10 wires and sells nothing.
- **The engine owns what exists while the power is on.** It receives a circuit compiled from the build and knows neither the build nor the rules.

A **playthrough** has one game mode, chosen when it starts and never changed. What the mode keeps is in the save of that playthrough and passes to no other.

## What the host asks, and what it tells

- **It asks for one thing: copies of parts.** The mode may refuse to hand out a copy, and nothing else. Moving a part, operating a control or switching the power needs no permission. A wire is a part, so a mode can limit wires too.
- **It asks last, and once.** The host first checks everything else, such as the holes being free. It then sends in one exchange every copy the change takes and every copy it gives back. An undo or a redo is one exchange too, however many parts it moves. If the mode accepts, the host applies the change, which can no longer fail; if it refuses, nothing has moved on either side.
- **A copy given back comes with its condition**: intact, damaged or burnt out. The mode decides what becomes of it. An exchange that takes nothing cannot be refused.
- **A refusal is a message key with typed arguments**, never a sentence.
- **It tells, after the fact, that the build changed and that the power went on or off.** The mode cannot refuse either.
- **The mode publishes how many copies of each part are left**, or that there is no limit, in a form the host's contract defines. A panel that lists the parts therefore works with any mode.
- **The mode reads the main build and never changes it.** Only the player's commands do.

The host's default mode answers through the same interface: no limit, nothing to win. It serves when none of the playthrough's mods brings a game mode.

The **Sandbox**, free play with every part and no limit, is a mod of its own shipped beside `core`, not a mode of `core` or of the program. It goes through the same interface, so it also shows that a mode owes nothing to the Career.

## Commands and state of mods

- A mod's command is an immutable record, routed by its type to one handler. The game mode's handlers are there only in the playthroughs it rules. A handler answers with nothing or with a refusal, and a handler that refuses has changed nothing.
- A mod publishes its state as an immutable object, found by its type. A reader must accept that nobody publishes it: there is no money in a playthrough without the Career.

## One logic thread

As in ADR-0007, the rules and the simulation share **one logic thread**. Commands, the player's and the mods', wait in one queue and are applied between two slices of simulation. The game mode is called on that thread only, so it needs no lock. The view talks to the thread through commands, snapshots and events only.

## Considered options

- **Money and inventory in the program, the same for every mode**: panels would be simpler, but every mode would be a Career with other goals. Refused by the author.
- **Taking each copy, then changing the build, and undoing both on a failure**: every failure would need its way back. Asking last leaves none to write.
- **Letting the mode refuse any command**: more freedom for a mode, but every new command would add a question, and no planned mode needs it. A minor version of the contract can add one.
- **Letting the mode change the build**: it would share the undo steps and the ownership of the build with the player.
- **Rules on their own thread**: every edit would cross a thread boundary and trials would race edits, as ADR-0007 already said.

## Consequences

- The interface is tried on four modes: the Career, the Sandbox, the default and a test mode with a fixed number of copies. One that serves only the Career is not finished.
- An undo whose copy is no longer in the inventory is refused. The offer to buy one, which V1 makes, is a rule of the Career, left to when it is built.
- A game mode that throws leaves the exchange in doubt, so the playthrough closes without saving over the last good file.
- A command waits for the end of the current slice. Slices are short in real time, so the wait goes unnoticed.

Decided in [L'interface d'un Game mode](https://github.com/ciN-6/electronic/issues/15); the Sandbox was added in [Rédiger les billets de l'étape 1](https://github.com/ciN-6/electronic/issues/20).

## Amendment: panels operate the build, and mods ask what a pin is joined to

**A panel may send four of the host's commands**: set a control, switch the power, name a part, write the kept data of a part. It sends them for the player, so "only the player's commands do" still holds. The code of a game mode, and any other code of a mod on the logic thread, may not.

**A mod asks which pins are joined to a pin**, and gets pins. Contacts that a control closes do not count.

Considered:

- **A number of net for each pin, as in V1**: direct, but the numbers change at each rewiring, and a mod that keeps one is wrong.
- **A yes or no for two pins**: finding what is wrongly joined to a leg would mean trying every pin.
- **Commands open to a game mode**: a challenge could cut the power by itself, but it would act on the player's build, and no planned mode needs it.

Amended in [Ce qu'un mod voit de la Build, et ce qu'il peut y changer](https://github.com/ciN-6/electronic/issues/93).
