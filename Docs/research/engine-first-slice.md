# Engine of the first slice: what an LED, a contention and a floating bus cost

Measured on 2026-12-25 for issue #9, with a throwaway engine: that of the branch `prototype/8-chip-contract`, plus a small nodal solver and the weighing of contended nets (branch `prototype/9-engine-scope`). It runs V1's whole W65C02S at 1 MHz.

Shared 4-core Xeon at 2.1 GHz, not the author's machine, Release, .NET 10, median of 7 runs of 0.2 s simulated, the cases alternating. The same case varied by up to a factor of two between runs: only the wide gaps mean something.

| Build | Speed |
|---|---|
| `NOP` by resistors, no LED | 2.4 MHz |
| Same, LED and 220 ohms on A0, solved at once | 1.8 MHz |
| Same, LEDs on A0 to A4, solved at once | 1.8 MHz |
| Same, LEDs on all 16 address lines, solved at once | 1.6 MHz |
| **LED on A0, solved with time steps** | **0.35 MHz** |
| **LEDs on A0 to A4, solved with time steps** | **0.16 MHz** |
| Data bus left in the air | 1.8 MHz |
| One EEPROM, no contention | 0.8 MHz |
| EEPROM always selected, in contention on writes | 0.8 MHz |
| Two opposite EEPROMs, 16 contended nets worked out per cycle | 0.7 MHz |
| Same, contention found but its voltages not worked out | 1.4 MHz |

- **Time steps are what costs, not the solver.** With 15 pF on each net and steps held to 10 mV, one edge took 87 solutions instead of 2.
- **Working out contended nets one by one halves the speed in the worst case.** The two last lines do not run the same program, since the bytes read differ, so the gap is indicative.
- **A floating bus costs about a fifth**, less than the machine's own variations.
- **Grouping counts even with no memory.** `NOP` with one LED: 2.2 to 2.3 MHz grouped, 1.5 MHz one wire at a time (two alternating series, one case at a time).

| Circuit | Solver | By hand |
|---|---|---|
| Output of 150 ohms, 220 ohms, LED (2 V, 10 ohms) | 7.89 mA | 7.89 mA |
| Output of 150 ohms, LED alone | 18.75 mA | 18.75 mA |

Not covered: a chip that reads a solved net, a group with several LEDs in series or in opposition, a push button, and the author's machine.
