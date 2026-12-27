# Ringing and ground bounce are formulas, worked out when the circuit is compiled

Two faults of real builds teach a tech each: a clock wire that is too long, and outputs that go up together with no capacitor beside the chip. Following them through time would need the solver at every edge. **The engine works out both when the circuit is compiled**, and the loop only compares numbers it already has. The host gives the engine the lengths of the wires and the distances, since it alone knows where things are.

## A wire that is too long

- **It gives extra edges to a pin that acts on edges**, though the level never came back to the opposite one. This is an exception to ADR-0018, by which no wire would ever do it with V1's oscillator, however long.
- **Such a pin may have thresholds for this alone**, 0.4 and 4.6 V for PHI2. When the voltage falls back below the high one after a rising edge, or rises above the low one after a falling edge, two edges follow the true one, 5 and 10 ns after it. Reading a 0 or a 1 keeps the ordinary thresholds.
- **Both directions count.** V1 counted rising edges only. In V2 the memory has answered by then, so the processor would only run one more right cycle.
- **The shape of the edge is V1's** (`EdgeShape.cs`): a series inductance and a capacitance to ground that grow with the shortest way through the wires, fed by a ramp through the resistance of the output. With 70 ohms and 3 ns, game values of the oscillator, it starts at about 25 cm; 20 cm is safe.

## Outputs that go up together

- **A false pulse of 10 ns** goes out on the outputs held at 0 when at least 8 outputs of a chip go up at the same instant and the jump of its ground is above 0.93 V.
- **The jump depends on the value and the distance of the capacitors** joined to the plus and the ground of the chip, measured in a straight line from the nearest lead to the nearest pin. For N outputs, a front of `t` ns and capacitors at `d` mm:

```
L = 20 + 1 / (sum of 1/(10 + d) + 1/300)        in nH; 320 with no capacitor
T = t / 0.8
x = 18.69 L N 15 pF / (T^2 + (5.89 x 50 ohm x 15 pF)^2)        L in H, T in s
V(L) = (x^-1.17 + 2.33^-1.17)^(-1/1.17)
w = 1 / (1 + (0.5 N 15 pF / C)^1.25)
jump = V(320) + w (V(L) - V(320))
```

- Capacitors of 10 nF or more count together, `C` being their sum. A smaller one counts alone. The smallest jump is kept.
- **What it gives for 8 outputs and a front of 8 ns**: 1.83 V with none; 0.92 V with 0.1 µF at 50 mm, 0.98 V at 60 mm, 0.74 V with two at 60 mm. 100 pF beside the chip leaves more than 0.93 V.

| Numbers | Status |
|---|---|
| 0.4 and 4.6 V; 8 ns, that of the 74HC00, lent to the 65C22 | Published |
| 18.69, 5.89, 1.17, 2.33, 0.5, 1.25 | Fitted to the model of `Docs/research/ground-bounce-capacitance.md` |
| 20 nH, 10 nH, 300 mm, 15 pF, 50 ohms | Estimated |
| 0.93 V, 8 outputs, 5 and 10 ns, 70 ohms and 3 ns, 10.5 pF | Chosen for the game |

## What a mod gives

The time an output takes to change, in nanoseconds; the thresholds a pin has for extra edges; the farads of a part and the two pins they are between. An output that gives no time neither rings nor makes its ground bounce. The formulas are the host's: no mod gives one. That of an edge is in its contract, where a chip that draws a signal uses it (ADR-0019).

## Considered options

- **No derailing, ringing seen on the oscilloscope only**: no exception to ADR-0018, but *A clean 1 MHz clock* would lose its fault.
- **An oscillator of about 5 ohms**: no exception either, but the length that derails depends on the thresholds, from 14 to 46 cm in the research.
- **A fixed rule for the capacitor, 10 nF or more within 5 cm**: easier to say, but two capacitors at 6 cm would do nothing.
- **V1's jump of 1.5 V or more**: a capacitor at 20 cm would be enough, and the distance would teach nothing.
- **The formula alone, with no minimum of 8 outputs**: two or three would already strike with no capacitor, long before the tech that explains it.

## Consequences

- With more than 8 outputs, a capacitor protects less far: about 2 cm for 12.
- The formula leaves the model where capacitors are small: 0.95 V instead of 1.18 for 100 pF against the chip.
- Nothing was measured on hardware, and no test has yet derailed a program in V2. The first one to write puts the oscillator on a wire of 30 cm.
- A capacitor placed anywhere else does nothing until the solver follows time. Telling the player is the mod's business.
- A chip that watches a signal gets the same shape of edge, at the place it touches: near the processor the dip goes below 4.6 V exactly when there are extra edges, and near the oscillator the edge is nearly clean. The dip and the extra edges agree on whether they are there, not on the instant: at 30 cm the dip comes after about 15 ns.
- It also gets a jump of the ground too small to strike, at its true height, so that a capacitor brought closer shows it shrinking. The jump is looked at only for a chip with a watched output.

Decided in [Formules du rebond d'un fil et du Ground bounce](https://github.com/ciN-6/electronic/issues/96).
