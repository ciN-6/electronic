# A digital net weighs its drivers, and an undefined level is seeded noise

Two common wiring mistakes, a net that nothing drives and a net that two chips drive to opposite levels, stay outside the solver.

- **A net weighs its drivers.** An output pulls the net towards its level through its internal resistance, declared in the part's data; a resistor whose other end is at a fixed voltage pulls it through its own ohms. The voltage is the average of what they pull to, each weighted by its conductance: one line of arithmetic. A supply joined by bare metal holds its voltage whatever else drives the net (ADR-0017). Each chip then reads 0, 1 or undefined by its own thresholds. A resistor between two nets that both change, or that meets an analog element, goes to the solver, which uses the same ohms.
- **Contention heats, a load does not.** A pin is in contention when its output drives a net against another output of the opposite level, or against a supply joined by bare metal, on a digital net and on a solved one alike. Heat keeps V1's rule and values: it counts pins, not amperes. Against a resistor or an LED, that part burns out and the chip never heats.
- **A released net keeps its voltage for 5 µs** of simulated time, then its level is undefined. A net never driven since the power went on is undefined from the start. A solved net that a capacitor still holds keeps the voltage the solver gives it.
- **An undefined level reads as noise**: a 0 or a 1 computed from the seed, the net and the instant, never drawn in sequence. Every chip reading the net at one instant sees the same value, and the number of reads changes nothing. The same rule serves a floating net and a voltage between the thresholds. Noise wakes no chip.
- **An edge joins two defined levels.** A pin sees one when it reaches the level opposite to its last defined one: 0, undefined, 1 is an edge; 1, undefined, 1 is not; nor is the first level it ever has. One exception: a wire that rings gives extra edges to a pin that acts on them (ADR-0032).

## Considered options

- **Strong and weak levels, and X for any conflict**, as in V1: simpler, but 47 ohms, 1 kilohm and 1 megohm would all behave the same, and a probe would have no voltage to show.
- **Contended nets sent to the solver**: the same voltage at a much higher cost, on a bus that may be in contention at every cycle.
- **No retention**, as in V1: a read with no memory selected would never give the last byte on the bus, as it does on a real build at 1 MHz. **The last value for ever**, as in the prototype: a forgotten wire would look sound.
- **Noise drawn at each read**, as in V1: grouping nets or letting chips sleep changes the number of reads, and so the run. **One draw held until the net is driven again**: a wrong wiring could work by luck for a whole run.
- **Noise that makes edges**: closer to a real clock wire left in the air, but the program would derail with no visible cause.
- **Heat worked out from the current**: no manufacturer of these chips publishes what it takes.

## Consequences

- Output resistances are estimates, since the datasheets do not publish them.
- The 5 µs come from V1's research (`Docs/research/bus-flottant.md` in `6502-builder`): 5 to 6 µs with the highest leakage of the datasheets and an assumed 40 pF. They cover the three cycles an `rts` without RAM needs at 1 MHz. One duration serves every net.
- The 65C22 keeps V1's rule when it comes: it holds D0 to D7 at their last level with no time limit.
- A processor whose clock wire is left in the air stops, instead of running at random.
- An output overloaded by a resistor or an LED does not suffer, though a real one would.
- Grouping nets must not change a result: a net of a group that is contended or floating is worked out on its own. At worst, two chips always opposed on a whole bus, it halves the speed (`Docs/research/engine-first-slice.md`).
- This replaces what ADR-0002 says of a digital net's level. ADR-0028 replaces the rest.

Decided in [Que lit un Net que rien ne pilote, ou que deux puces pilotent ?](https://github.com/ciN-6/electronic/issues/7).
