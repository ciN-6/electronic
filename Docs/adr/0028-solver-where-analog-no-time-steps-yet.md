# The engine solves in volts where the circuit is analog, and the first slice solves without time steps

Replaces ADR-0002, which had no general solver. The engine simulates electronic circuits: nets that only join digital pins are levels in an event queue, and nets that an analog element touches are solved in volts and amperes, whatever the player wires. A prototype showed that both halves are needed: every net solved runs at 4 kHz, digital nets kept out of the solver at about 1 MHz (`Docs/research/circuit-engine-prototype.md`).

That engine is not built in one go. Stage 1 of the first slice makes a W65C02S count on LEDs, so it gets what that build uses, and the rest comes with the first part that needs it.

## In stage 1

- **Net sorting, at compilation.** What the player wires decides. A net that touches an LED is solved, and so is a net joined to it by a resistor. A resistor to a fixed voltage leaves its net digital (ADR-0018). A net that a switch or a button touches is solved too, open or closed, so that operating it compiles nothing again.
- **Grouped buses from the start.** They decide how levels are kept in memory: adding them later would rewrite the core of the engine.
- **A solver that answers at once.** With resistances, fixed voltages and one-way elements such as an LED, nothing in the circuit remembers the past: the voltages follow from the state of the outputs at that instant. So a group is solved when something driving it changes, in the first of the two steps of an instant (ADR-0019), and costs nothing otherwise. It is still nodal analysis on any wiring, not a list of known circuits. Points that nothing joins to a fixed voltage follow the rule of floating nets; when a contact joins two floating nets, they take the average of what they kept, for as long as the older had left.
- **An LED with no resistor burns out.** The outputs of the W65C02S are declared at 50 ohms. An LED straight on an address line then takes 50 mA for the 30 it stands, and burns out after 1.5 s lit; straight between the rails, in 0.11 s. The rule is V1's: the overload grows by (current ÷ limit − 1) per simulated second, never goes down while the power is on, and opens the element at 1.
- **The rules already decided**: contention, floating nets, undefined levels and edges (ADR-0018), delays and the two steps of an instant (ADR-0019), shorts between supplies and wrong voltages (ADR-0017).

## Later, and with what

| Waits | Comes with |
|---|---|
| Heat and damaged chips: a net in contention has the right voltage, but no chip suffers from it | The EEPROM, the first chip that can fight the processor for the bus |
| Sleep, and what the contract of a chip says of it | The first memory |
| Time steps, capacitors that charge, inductors, transistors, and how solver time joins the event queue | The first part that needs them |
| The ringing that wires give a net, by a formula and not by the solver (ADR-0032) | The crystal oscillator: the clock module never makes a wire ring |
| The waveform of a probe | The oscilloscope |
| Ground bounce | The LCD or the 65C22 (ADR-0017) |

## How 1 MHz is measured

A benchmark in `bench/` runs the build of the slice, a W65C02S reading `NOP` with three LEDs on A0 to A2, in Release. The clock module stops at 500 Hz, so the benchmark clocks the build at 1 MHz with a part of its own. The author runs it on their computer (Ryzen 7 5800X) at the end of stage 1: it passes at 1 MHz of simulated clock or more. It is run again at the end of stage 2, with the validation running (ADR-0030). The CI does not judge speed, because its machines are shared; it checks that the loop allocates nothing.

## Considered options

- **Time steps from the first slice**: the engine would be tried whole, but no part of the slice would show a difference. On a trial engine, one LED on A0 at 1 MHz ran about five times slower (`Docs/research/engine-first-slice.md`).
- **V1's local models**, one analog net at a time: enough for this LED, but thrown away at the first circuit they cannot express, such as capacitors in series.
- **Outputs of 150 ohms**: an LED with no resistor would take 19 mA and live, and the resistor would teach nothing. The datasheet gives only a maximum, 250 to 571 ohms, so 50 is a value chosen for the game, the one V1 gives the 65C22.
- **Heat now**: V1's rule is ready, but in this build only a wire from an output to a rail would set it off.
- **A speed threshold in the CI**: it would fail on a slow runner with nothing wrong in the code.

## Consequences

- Simulated time is a whole number of nanoseconds everywhere in stage 1. The time of the solver's steps, shorter than that, is settled with the first part that needs them.
- When time steps come, a group with no capacitor or inductor keeps its instant answer: a LED must not slow down because a capacitor exists elsewhere.
- Until the EEPROM, an output wired to a rail harms nothing.
- The reference values of ngspice wait for time steps. In stage 1 the solver is checked against circuits worked out by hand.
- What ADR-0002 calibrated for wires, 25 cm for the crystal oscillator, stays the starting point when ringing comes.

Decided in [Portée du moteur dans la première tranche](https://github.com/ciN-6/electronic/issues/9).

## Amendment: a resistor may follow a control

The mod gives its ohms at the first and the last position of the control, and the engine takes the straight line between them. **A net that such a resistor touches is always solved**, a fixed voltage aside, as for a switch: turning it compiles nothing again. Its ohms never reach 0, where it would be bare metal and the nets would have to be sorted again.

This was tried on a throwaway copy of the engine: the voltages were those of a circuit loaded afresh, and nothing was allocated over 100 000 turns.

Considered:

- **Ohms for each position**: any curve, but hundreds of numbers to write. It can be added later.
- **Ohms worked out by the code of the part**: a potentiometer would need a chip, called in the loop.
- **0 ohms accepted and replaced by a very small value, as in V1**: a value the author of the mod did not write and does not see.

Amended in [Contrôles et résistance variable](https://github.com/ciN-6/electronic/issues/92).
