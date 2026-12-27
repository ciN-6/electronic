# Supplies are ideal, and what that hides is a rule

A supply holds a fixed voltage between its two terminals, whatever the current, with no drop in rails or wires. The voltage is data of the part. Ground is only the net the others are counted from. The solver is kept for the nets that need it: a supply with a terminal on ground gives it nothing to solve, and analog groups stay separate and can sleep.

What an ideal supply cannot show is a rule of the engine, outside the solver:

- **Short.** Bare metal joining supplies that cannot all hold their voltage cuts the power of the chips on those nets, and burns those supplies out after 0.5 s of simulated time. Supplies that agree may share their nets.
- **Wrong voltage.** A chip declares its voltage range. Below it, the chip is off; above its maximum, or reversed, it does not run either, and burns out after 0.5 s of simulated time. The time adds up while the power is on, as it does for a short.
- **No shared ground.** A chip that shares no ground with what drives a net reads it as if nothing drove it.
- **Ground bounce.** V1's rule: eight outputs of a chip rising together give a false pulse on its outputs that should stay low, unless decoupling capacitors, by their values and distances, hold the ground still (ADR-0032 gives the formula, which replaces V1's fixed 5 cm). It comes with the LCD or the 65C22, not in the first slice, where nothing could set it off.

## Considered options

- **An internal resistance declared by the part**: the voltage sags under load, but every analog element on a supply joins one group, woken by any change in it. It can be added later as optional data of a part, if a tech needs it.
- **Real rails and wires, chips included**: ground bounce would come out of the calculation, but nearly every net would go to the solver. Measured at 0.09 kHz with every net solved (`Docs/research/circuit-engine-prototype.md`).
- **A supply that holds a net at 5 V or at ground**, as in V1: no 9 V battery, and no battery in series with a charged capacitor, as in the charge pump of `Docs/Spec/scenarios.md`.
- **Ground bounce computed for each chip by the solver**: package inductances and output resistances are not published, so the result would still rest on estimates.

## Consequences

- No voltage sags under load, and a supply drawn past its limit without a short goes unnoticed.
- A decoupling capacitor between the terminals of a supply changes nothing in the solver: only the ground bounce rule gives it its use.
- This replaces what ADR-0002 says of power rails. ADR-0028 replaces the rest.

Decided in [Alimentations : idéales ou réelles, et que devient le Ground bounce ?](https://github.com/ciN-6/electronic/issues/6).
