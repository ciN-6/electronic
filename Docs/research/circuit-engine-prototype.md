# Circuit engine: what each level of physics costs

Measured on 2026-12-25 with a throwaway prototype, branch `prototype/circuit-engine`, commit `7762304`. What was kept from it is in `Docs/Spec/v2.md`, under The simulation engine.

## What was measured

A cut-down 6502 computer with a 1 MHz clock: processor (a dozen opcodes), ROM, RAM, output port, NAND decoding, 29 nets, and 8 LEDs on the port in most versions. Chips are behaviours behind electrical pins. The solver is nodal analysis with an adaptive time step (TR-BDF2), Newton iterations for diodes and transistors, and independent groups of nets that sleep once settled.

Every bus cycle is compared with the same program run on perfect memory. **No version had a wrong cycle.**

Ryzen 7 5800X, one thread, Release, .NET 10, median of 3 runs of 1 s, one version at a time.

| Version | Speed | Real time at 1 MHz |
|---|---|---|
| Digital nets skip the solver, no analog part | 1372 kHz | 1.4 × |
| Same, 8 LEDs | 917 kHz | 0.92 × |
| Same, 8 LEDs and a charge pump switching at 1 MHz | 29 kHz | 34 times slower |
| Every net solved, one capacitance per net, ideal supplies | 17 kHz | 58 times slower |
| Every net solved, wire inductance, ideal supplies | 4.4 kHz | 230 times slower |
| Same, 50 mV tolerance instead of 10 mV | 8.8 kHz | 114 times slower |
| Every net solved, wire inductance, chips fed through real wires | 0.09 kHz | about 11 000 times slower |
| Same, 50 mV tolerance | 0.21 kHz | about 4 800 times slower |

## What it says

1. **Solving every net at every edge does not come near real time**, even in its lightest form ([replaying edges](#replayed-edges) does). The prototype is not tuned; a tenfold gain, which nothing here proves, would still leave wire inductance at about 44 kHz.
2. **Real supplies are the step that costs most.** They join every net into one group of 233 unknowns, so nothing can sleep while the clock runs. They are also what would make ground bounce come out of the calculation.
3. **The shortcut reaches about 1 MHz, but only while the analog parts are quiet.** Three unknowns and two diodes that switch on every cycle bring it from 917 to 29 kHz. Fast analog parts are the real difficulty, whichever way is chosen.
4. **The shortcut allocated nothing in the loop.** Each digital net's delay was measured once by the solver, when the circuit was compiled.

## Replayed edges

Same branch, commit `d0091ad`, in C#. An edge on a net that starts from rest always gives the same curve. So the solver computes it once, until the net is at rest, and it is replayed afterwards: threshold crossings, pin by pin, and voltages. When an edge comes before the net is at rest, the solver starts from the exact state at that moment, and that continuation is remembered too.

Every net has its wire inductance, supplies are ideal, and the 8 LEDs are included.

| Version | Speed |
|---|---|
| Digital nets skip the solver | 935 kHz (905 to 969) |
| **Replayed edges** | **647 kHz** (610 to 655) |
| Replayed edges, 0.4 uH between pins | 624 kHz (571 to 658) |
| Every net solved at every edge | 4.4 kHz |

Median of 9 runs of 0.6 s, alternating, except the last line (5 runs of 0.8 s).

- **About 145 times faster than solving every edge, for the same physics.**
- **The same events.** Over 500 cycles, the 11 311 threshold crossings match those of the full solver, one for one, within 0.2 ps with 10 mV steps. No wrong bus cycle.
- **The same voltages, within the solver's own error.** Widest gap 0.9 mV with ordinary wires. With 0.4 uH it is 25 mV with 10 mV steps and falls to 1.5 mV with 0.1 mV steps (120 cycles).
- **A small cache.** 230 curves and 0.7 MB for the whole computer, reached in the first 0.4 s and unchanged after 750 000 cycles. 99.998 % of edges were replayed.
- **Precision is free once the curves are known:** 1 mV steps run as fast as 10 mV steps.
- Nothing is allocated once the curves are known.

### When the build grows

Commit `d9982ee`. Memory chips are added on both buses, never selected: each listens to 14 address lines and sits on the 8 data lines. Median of 5 runs of 0.6 s, alternating; no wrong cycle.

| Chips added to the 6 of the computer | Digital nets skip | Replayed edges | Events per cycle, replayed |
|---|---|---|---|
| 0 | 950 kHz | 643 kHz | 31 |
| 2 | 815 kHz | 418 kHz | 43 |
| 5 | 712 kHz | 288 kHz | 62 |
| 10 | 558 kHz | 186 kHz | 93 |

The time per cycle grows in a straight line, about 0.4 us per chip with replayed edges. What costs is the number of pins that see an edge, since each one is an event of its own; a chip on which nothing moves costs next to nothing. [Grouped buses and sleeping chips](#grouped-buses-and-sleeping-chips) remove most of this growth where digital nets skip the solver; they were not tried with replayed edges.

What it does not cover:

- **Real supplies.** They join every net into one group that is never at rest, so its curves should hardly ever repeat. Not tried.
- **Analog parts with a slow state**, such as a charge pump, whose starting voltage changes on every cycle. See [From event to event](#from-event-to-event).
- **Edges that cut a curve at an arbitrary moment**, such as two clocks with no relation between them on one net. Each cut would be a new curve; the cache needs a limit and a way back to the solver.
- One program only, a short loop.

## Grouped buses and sleeping chips

Same branch, commit `787971f`, in C#. Digital nets skip the solver, 8 LEDs. Two changes:

- **Grouped buses.** Nets driven by the same chips travel as one number and one event. The engine finds them when the circuit is compiled: here 17 address and control lines, 8 data lines, 2 select lines. A net with a pin that acts on an edge, such as a clock, is never grouped, nor is a net with an analog part.
- **Sleep.** A memory chip that is not selected, with its outputs off, is not woken by the bus.

Median of 5 runs of 0.4 s, alternating. The chips added are memory chips on both buses, never selected.

| Chips added | One wire at a time | Sleep only | Grouped only | **Both** |
|---|---|---|---|---|
| 0 | 904 kHz | 973 kHz | 1336 kHz | **1408 kHz** |
| 2 | 811 kHz | 910 kHz | 1228 kHz | **1406 kHz** |
| 5 | 688 kHz | 863 kHz | 1028 kHz | **1394 kHz** |
| 10 | 539 kHz | 758 kHz | 859 kHz | **1358 kHz** |
| 20 | 367 kHz | 607 kHz | 584 kHz | **1296 kHz** |

- **A bigger build hardly slows down any more:** 8 % with 20 chips added, against 59 %.
- **The behaviour is the same.** Over 20 000 cycles, every bus cycle is the same with and without each change, on five wirings, two of them wrong on purpose (two address wires crossed at the ROM) and two with a LED on an address line.
- **A net that rings goes to the solver only if a pin acts on its edges.** With 20 chips added, the data lines grew long enough to ring. Sending them to the solver dropped the speed to 1 kHz. They are only read once settled, so they keep their digital path and take the delay after which they are stable; the bus cycles were the same as with the solver over 300 cycles.

What it does not cover: chips that are selected in turn, two chips driving the same line at once, and lines of a group that arrive at slightly different times (they share the longest delay).

## From event to event

Same branch, commit `809f0f8`, in C#. Diodes and transistors are made of straight segments; between two changes of segment the circuit is linear, so its exact solution is known and no time step is needed. The judge is the full solver with 0.5 mV steps. Median of 5 runs of 0.15 s, one at a time.

| Circuit | Full solver, 10 mV steps | Jumps, on or off | Jumps, 16 segments | Jumps, 40 segments |
|---|---|---|---|---|
| Charge pump, 2 diodes, 1 MHz | 29 us, 1 mV | **5.4 us, 15 mV** | 32 us, 2 mV | 57 us, 1 mV |
| Pump in 2 stages, 4 diodes | 44 us, 12 mV | **10 us, 10 mV** | 89 us, 3 mV | 174 us, 3 mV |
| Pump in 4 stages, 8 diodes | 100 us, 43 mV | **32 us, 60 mV** | 278 us, 3 mV | 583 us, 8 mV |
| Transistor as a switch, 1 MHz | 42 us, 612 mV | **3.2 us, 104 mV** | 25 us, 19 mV | 57 us, 23 mV |
| Transistor amplifier, 10 kHz | 17 us, 4 mV | 1.7 us, **1149 mV: wrong** | 1.7 us, 29 mV | **2.0 us, 10 mV** |

Each cell is the time per period and the widest gap with the judge over two periods. The gaps of the switch fall on its steep 5 V edges, where a small delay makes a large gap.

In the 6502 computer with 8 LEDs, median of 5 runs of 0.6 s:

| Version | No pump | Pump, solver | Pump, jumps, on or off |
|---|---|---|---|
| Digital nets skip | 941 kHz | 32 kHz | 149 kHz |
| Replayed edges | 631 kHz | not measured | 134 kHz |

- **For what switches, "on or off" is enough:** 3 to 13 times faster than the solver, and the pump gives 8.488 V against 8.474 V.
- **For what amplifies, "on or off" is wrong:** the gain is 4.5 times too large. With 40 segments it is within 1.2 %, and still 8 times faster than the solver, because a small signal crosses few segments.
- **No single setting suits both.** Many segments on a part that switches fast are slower than the solver. The setting would have to follow the use of the part; how to choose it was not tried.
- **It grows with the number of diodes that switch:** 5, 10, then 32 us for 2, 4 and 8.
- A pump at 1 MHz still costs more than the whole rest of the computer.

What it does not cover: inductors, outputs that disconnect, a digital pin reading such a circuit, and a node without capacitance.

## The solver in C++

Same branch, commit `0372f52`. Only the solver's step is in C++, in a DLL that works on the arrays of the C# program; the chips, the nets and the event queue stay in C#. It is a line-for-line port, built with GCC 13 (`-O3`, AVX2).

Both solvers gave **the same voltages to the last bit** on the six builds below, after the same number of steps. That holds on this computer, with both taking `exp`, `log` and `cbrt` from Windows.

| Version | C# | C++ | Gain | Time spent in the solver |
|---|---|---|---|---|
| Digital nets skip, 8 LEDs | 910 kHz | 958 kHz | 1.05 | 23 % |
| Same, and a charge pump at 1 MHz | 31.2 kHz | 35.1 kHz | 1.13 | 85 % |
| Every net solved, one capacitance per net | 17.2 kHz | 19.2 kHz | 1.12 | 66 % |
| Every net solved, wire inductance | 4.45 kHz | 5.12 kHz | 1.15 | 79 % |
| Every net solved, real supplies | 0.09 kHz | 0.14 kHz | 1.5 | 99 % |
| Same, no LED | 0.21 kHz | 0.33 kHz | 1.6 | 97 % |

Median of 5 runs of 0.6 s each, the two solvers alternating. The last column is measured on the C++ version and includes the cost of the measure itself, so it is a little high.

- **The language is not what limits the engine.** C++ gains 5 to 15 % on small groups and about 50 to 60 % on the one large group.
- An empty call into the DLL takes about 3 ns: the border between the two languages costs nothing that matters.
- Freer compiler options (Zen 3, fused multiply-add) did not help.
- A solver redesigned for vector instructions was not tried, in either language.

## The solver against known circuits

| Circuit | Gap with the exact answer |
|---|---|
| Divider, capacitors in series, diode, NPN in its active region | under 0.01 mV |
| RC, widest gap on the curve | 9 mV |
| RLC ringing over 300 ns, widest gap | 116 mV with 10 mV steps, 34 mV with 1 mV, 8 mV with 0.1 mV |
| Charge pump | 8.463 V; no exact answer, but 0.7 mV from the result with a 20 times finer tolerance |

## Limits

- The processor and its bus are simplified; a full W65C02S, a 65C22 and an LCD would be slower.
- Thresholds are 2.2 V and 2.8 V for every input, not those of the datasheets. Longer wires (0.4 uH between pins) gave no extra clock edge with them, so ringing that derails a program is **not** reproduced here, nor is the case where a net must leave the shortcut because it rings.
- Component values are plausible, not measured. Ground bounce itself was not studied.
- No comparison with an outside simulator such as ngspice.
