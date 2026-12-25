# Circuit engine: what each level of physics costs

Measured on 2026-12-25 with a throwaway prototype, branch `prototype/circuit-engine`, commit `7762304`. It informs open question 4 of `Docs/v2.md`; it does not settle it.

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

1. **Solving every net does not come near real time**, even in its lightest form. The prototype is not tuned; a tenfold gain, which nothing here proves, would still leave wire inductance at about 44 kHz.
2. **Real supplies are the step that costs most.** They join every net into one group of 233 unknowns, so nothing can sleep while the clock runs. They are also what would make ground bounce come out of the calculation.
3. **The shortcut reaches about 1 MHz, but only while the analog parts are quiet.** Three unknowns and two diodes that switch on every cycle bring it from 917 to 29 kHz. Fast analog parts are the real difficulty, whichever way is chosen.
4. **The shortcut allocated nothing in the loop.** Each digital net's delay was measured once by the solver, when the circuit was compiled.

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
