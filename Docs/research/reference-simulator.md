# Reference simulator for the solver tests (issue #4)

## Answer

Use **ngspice** (Modified BSD licence, release 47 per its manual page). Generate the reference values once, offline, from pinned ngspice netlists in batch mode, and commit the netlists and the resulting numbers. CI then only reads committed files and never runs ngspice. Committing the outputs and netlists creates no obligation beyond keeping the copyright notice if ngspice source or binaries are themselves redistributed. The solver test tolerances are a proposal (see below), not a decision.

## Evidence

### Licence
- The ngspice COPYING file says: "The ngspice license is the `Modified BSD' license", copyright "1985 - 2018, Regents of the University of California and others". Redistribution in source form must keep the copyright notice; in binary form the notice must be reproduced in the documentation. Names may not be used to endorse derived products. Some files carry other licences (e.g. LGPL for some parser files). Source: https://github.com/ngspice/ngspice/blob/master/COPYING
- The licence restricts redistribution of ngspice itself. It does not cover the numbers or netlists a user produces with it. The COPYING file contains no clause about program output. Only the LGPL text, for components that use it, mentions output, and only where the output is a work based on the library. Not a concern for committed values.
- The examples folder is also covered by the BSD licence per the COPYING text ("source, test and example files"). Copying an example netlist verbatim would therefore carry the notice; writing our own netlists does not.

### Reproducible reference values
- ngspice runs non-interactively with `-b` (batch mode) and writes the log to a file with `-o` (man page): https://github.com/ngspice/ngspice/blob/master/man/man1/ngspice.1
- Plan: one netlist per circuit with pinned `.options` (reltol, abstol, vntol, chgtol, trtol, method, gmin, all written out explicitly so defaults cannot drift), a control block that writes the node voltages to CSV, and a script that regenerates them. Commit the netlists, the CSVs, the ngspice version, and the script. The tests read the CSVs.
- The control command used to write CSV (`wrdata`) and the exact output format were not verified in this session. Check against the manual before writing the script.
- Manual index (release 47 PDF, and an updated development manual): https://ngspice.sourceforge.io/docs.html . The HTML manual is about 4.8 million characters, so it was only sampled.

### Diode model (ngspice level 1 `D` element)
Default parameters, from `DIOsetup` (https://github.com/ngspice/ngspice/blob/master/src/spicelib/devices/dio/diosetup.c):
- IS = 1e-14, N = 1, RS: conductance 1/RS (no default value given in this excerpt), CJO = 0, VJ = 1, M = 0.5, TT = 0, IBV = 1e-3, EG = 1.11, XTI = 3, FC = 0.5 (`DIOdepletionCapCoeff`), KF = 0, AF = 1.
- Clamp: IS is set to `CKTepsmin` if it is not positive (same file, line 269).
- BV default: not found in the file read; open.

Equations, from `DIOload` (https://github.com/ngspice/ngspice/blob/master/src/spicelib/devices/dio/dioload.c):
- Forward: `Id = IS*(exp(Vd/(N*Vt)) - 1) + GMIN*Vd`, with `Vt = k*T/q`.
- Reverse and breakdown region: separate branches (`cdb = -csat*(1+arg)` and `cdb = -csat*evrev`).
- Depletion charge uses VJ, M and FC; diffusion charge `TT*Id`.
These are the terms the solver must match. Use the same N, IS, VJ, M, FC, TT and temperature in the netlist and in the solver's parameters.

### BJT model (Gummel-Poon, `Q` element)
Defaults, from `bjtsetup.c` (https://github.com/ngspice/ngspice/blob/master/src/spicelib/devices/bjt/bjtsetup.c):
- IS = 1e-16 (note: not the diode default), BF = 100, BR = 1, NF = 1, NR = 1, ISE = 0, NE = 1.5, ISC = 0, NC = 2, RB = RC = RE = 0, CJE = 0, VJE = 0.75, MJE = 0.33, CJC = 0, VJC = 0.75, MJC = 0.33, XCJC = 1.0, TF = TR = 0, EG = 1.11, XTI = 3, KF = 0, AF = 1.
- VAF and IKF defaults: not found in the excerpts read (open).

Equations, from `bjtload.c` (https://github.com/ngspice/ngspice/blob/master/src/spicelib/devices/bjt/bjtload.c): forward and reverse junction currents `cbe = IS*(exp(vbe/(NF*vt)) - 1)`, `cbc` the same with NR, with a reverse-bias branch `-IS*(1+arg)` where `arg = (3*vt*NF/(vbe*e))^3`. Collector current uses the Gummel-Poon base charge term `qb` (from VAF and IKF) and BF/BR. The full model is documented in the manual's BJT section; that section was not read in full (see open items).

### Solver tolerances and integration (defaults)
From `cktinit.c` (https://github.com/ngspice/ngspice/blob/master/src/spicelib/devices/cktinit.c) and `cktdefs.h` (https://github.com/ngspice/ngspice/blob/master/src/include/ngspice/cktdefs.h):
- RELTOL = 1e-3 (the HTML manual states the same default, section 1.4.1, https://ngspice.sourceforge.io/docs/ngspice-html-manual/manual.xhtml)
- ABSTOL = 1e-12 A (current), VNTOL = 1e-6 V (voltage), CHGTOL = 1e-14 (charge), TRTOL = 7 (transient error factor; used in `cktterr.c`), GMIN = 1e-12 S.
- Integration: `TRAPEZOIDAL` (trapezoidal rule), max order 2.
- Manual text (section 1.4): branch currents converge "to within a tolerance of 0.1% or 1 picoamp, whichever is larger"; node voltages "to within 0.1% or 1 microvolt, whichever is larger".

### Proposed test tolerances (a proposal, the author decides)
- Reference runs: tighten the options so the reference is closer to exact than the solver needs, e.g. `reltol=1e-6 abstol=1e-15 vntol=1e-9 chgtol=1e-18 trtol=1`, and `method=gear` cross-checked against `trap` for the RLC circuit. Keep the default-option run as a second data set to show sensitivity.
- Our solver's measured gaps (prototype, `Docs/research/circuit-engine-prototype.md`, "The solver against known circuits"): divider, series capacitors, diode and active-region NPN under 0.01 mV; RC 9 mV; RLC ringing 116 mV with 10 mV steps, 34 mV with 1 mV, 8 mV with 0.1 mV. The charge pump has no exact answer.
- A test tolerance tighter than the measured gap would fail on the current prototype. For a DC divider, something like 100 uV is more than 10 times the measured gap. For transients, a tolerance near 1 % of the signal swing would match the measured RC gap at fine steps. These numbers are to be fixed once the reference is generated.

## What stays open

- The BV default for the diode and the VAF/IKF defaults for the BJT were not read.
- Exact BJT equations: only the C code was read, not the manual section 7.3 that documents them.
- The `wrdata` command, the CSV output format, and whether ngspice output is bit-identical across platforms and versions (not verified; pin the version and check on two machines).
- The charge pump has no published reference answer; it can only be compared with a reference run from the same netlist.
- Other simulators (Xyce, Qucs-S, LTspice) were not researched: their licences and model details are unverified. The question stays whether to choose ngspice or another tool; this file gives facts only.
- The author must choose the tolerance values and whether to use the tight-option reference or the default one.
