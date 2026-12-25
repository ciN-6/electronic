# Continuous, silent validation instead of a check button per tech

A tech does not come with a button that tells the player "this works" or "this is wrong". It comes with **validations** that run continuously and are the only judge. A validation sends its inputs, if it has any, through a **part** it hands the player when needed (a chip, a drive, an Arduino); some have none and only watch a fixed program run. It reads the answers through interface parts only, never nets, wires or the inside of a chip. It runs live whenever the computer runs and its part is wired, with nothing to start, for as long as a tech still needs it (ADR-0014).

On the main build the judge is **silent**: a wrong answer simply does not count, the **trial** breaks and a new one starts, and the game speaks up only with good news: a tech has succeeded (all its success conditions are met, ADR-0014), or is unlocked. The player is not told "this is wrong" while they are still building. Silent means no pop-up and no screen listing what is wrong; the progress of the current trial is shown discreetly, and falling back to zero is the only sign that an answer did not count. Feedback comes in two places only:

- a **hint**, asked for by the player, free: first what the judge saw (what was sent, what was expected, what came back), then written pointers for the tech, each more precise than the last;
- the **customer's verdict** when an **order** is delivered: the first gaps between what was asked and what came back. Each failed delivery lowers the profit, never below zero.

Because the judge only sees the interface, it cannot name a cause: the rule "the symptom, never the cause" holds by construction.

## Amendment: the figure of an explanation may show a leg wrong or right (issue #262)

This ADR first ruled out anything that reads the wiring to tell the player "this is wrong" while they build. Issue #262 makes one exception, confirmed by nicolas: a pinout figure in a tech's explanation colours each leg it highlights green (right), red (wrong) or yellow (not decided), live on the main build, power on or off. The colour comes from the **expected connections** the tech declares in its data and from the build's **Nets** alone, never from levels, and it is decided only when the build's Topology changes. The reason is practical: a leg that never changes leaves the player unable to tell whether they wired it, and the explanation is where they are told what to wire.

The exception is as narrow as it can be:

- it is the explanation's figure and nothing else: **validations stay silent** and never read an expected connection, the Datasheet's pinout keeps its colours, and no announcement, pop-up or list says that something is wrong;
- red says "this leg" and nothing more: no cause, no other pin named;
- a pin the tech declares nothing for stays yellow whatever is joined to it, so a problem that leaves the player to find the wiring is not given away.

## Considered options

- **A check button per tech, as in the JavaScript prototype** (`game/js/missions.js`): a tick for every small step. It holds the player's hand, interrupts them while they build, and the prototype's checks read the wiring (`ext('VDD') === 'vcc'`), which names the cause.
- **A one-off check per tech kept apart from the measuring**: two mechanisms doing the same thing, and a "checked" state the tech tree does not need, since techs unlock on another tech's success.
- **Reporting every wrong answer on the main build**: useful, but it nags; the hint gives the same facts when the player wants them.
- **Hiding the trial's progress as well**: purer silence, but the player cannot tell whether the build is answering at all; a counter that grows or starts over says no more than "not yet".
- **Ticking the numbered steps of an explanation as the game sees them done**: the player would see exactly where they are, but the game would have to read the wiring, and a step left unticked names the cause. The Instruction panel counts the **parts to place** instead: that a part is on the build says nothing of whether it is wired right. Since the amendment above, the wiring is read in one place, the colour of a highlighted leg of a figure, which names a leg and not a step or a cause; the steps stay unticked.

## Consequences

- A tech is either locked or unlocked; there is no "checked" state. That it has succeeded is never lost and says nothing of the build as it is now. It unlocks when all of its unlock conditions are met (ADR-0003), and its prerequisites follow from the techs whose success it waits for and from the techs that unlock the parts it waits for.
- The first steps of the prototype (seat the CPU, power it, tie its inputs, add the clock) have no check of their own. Placing one of their parts may unlock the next tech, as a tutorial (ADR-0003), but whether they are right is judged only by the first validation, which succeeds once all of them are in place.
- The player only learns that everything is right when a trial completes, a record moves, or a tech succeeds or unlocks, so hints must be good enough to find the way. Once the tech has succeeded, the pointers already shown stay, but no judge looks at the build for it any more (ADR-0014).
- Validations, orders and hints share one machinery: inputs drawn from the **seed**, a judge reading interface parts in simulated time, and the gaps it saw. Replaying the same seed reproduces a failure exactly.
- Interface parts and validation classes become part of the modding contract; so does the figure's pin state (`IFigure`, `PinState`), which lets a mod's figure do as the pinout does.
- The text-free feedback of the figure is the only place the game says a connection is wrong. It is live and silent in every other way: it breaks no trial, costs nothing and is not a hint. Its cost is that each tech declares its expected connections beside its text, and a figure left to the player (a problem) declares none.
