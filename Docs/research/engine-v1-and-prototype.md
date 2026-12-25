# Engine: what V1 and the prototype give to V2

Issue #5. Read, not run: no test or build was executed for this note.

Sources:

- V1: repository `6502-builder`, `main` at commit `c25b817`. `Sim:` is `src/RetroComputer.Simulation/`, `Mod:` is `modding/RetroComputer.Modding/`, `T:` is `tests/RetroComputer.Simulation.Tests/`.
- Prototype: branch `prototype/circuit-engine` at `787971f`. `P:` is `prototypes/circuit-engine/`.
- V2: `Docs/v2.md` on `main` at `3b6ed27`.

Numbers after a file name are line numbers.

## Answer

- **Event queue:** V1's binary heap can be brought over almost as it is. Its payload and the loop around it change. The prototype's queue adds nothing to it.
- **Simulated time:** V1's loop gives the frame (integer nanoseconds, instants known in advance such as a burn-out, cancelled events). The prototype gives the solver's time steps, in `double`. V2 has to join the two: neither does.
- **Compilation:** V1 turns a build into nets (holes, wires, contacts, recompiling while running). The prototype starts from nets written by hand and sorts them (digital or solved, groups, grouped buses). They are two stages, not two versions of one. The first can be brought over, the second is written anew, as `Docs/v2.md` 385 already says.
- **Tests:** V1's tests of behaviour keep their scenarios and expected values, but none of the engine's tests compiles unchanged in V2: they use V1's `IChip`, `PartData` and `IChipContext`, and their builder plants the parts on the core mod's `Breadboard` (`T:CircuitBuilder.cs`), which the host may not know. The prototype has no tests: `P:Checks.cs` prints values next to exact ones and asserts nothing.

## Piece by piece

Test counts are `[Fact]`/`[Theory]` methods.

| Piece | Bring over, with tests | Write anew | Why |
|---|---|---|---|
| **Heap** | `Sim:EventQueue.cs` 7-71: structs, order by (time, sequence), capacity reserved at compilation (15-20; `Sim:SimulationEngine.cs` 276) | Event payload | V1's event carries a `PartSlot` and a chip's event id (77). The prototype's carries a kind, an `object` and an integer (`P:Sim.cs` 33), for five kinds: solver step, chip, net, pin crossing, grouped lines (235-259). It is the same heap (265-286) with a fixed 1024 entries that grows in the loop (34, 267). No V1 test targets the queue itself |
| **Cancelled events** | Generation number (`Sim:EventQueue.cs` 73-77; `Sim:SimulationEngine.cs` 387-388). `T:PowerTests.cs` 74 | | The prototype versions solver groups only (`P:Sim.cs` 237, 250, 257): a chip's event is never cancelled |
| **Simulated time** | `long` nanoseconds, `Advance` up to a target, burn-outs taken before the events due at the same instant (`Sim:SimulationEngine.cs` 357-404). `T:BurnOutTests.cs` 82 (same nanosecond however time is cut), `T:SupplyShortTests.cs` 31 | Solver time and its link to the queue | Prototype time is `double` (`P:Sim.cs` 33, 35) and the solver takes steps under 1 ns (`P:Solver.cs` 344, 349), which `long` nanoseconds cannot hold. Its `1e-9` ns margins (`P:Sim.cs` 211; `P:Solver.cs` 342, 374) are smaller than the spacing of `double` values past 2^23 ns, about 8.4 ms (effect not tested) |
| **One instant** | The idea of rounds: every net of a round is resolved, then the woken parts are called (`Sim:SimulationEngine.cs` 1414-1435); `X` after 1000 rounds (1422-1426, 1498-1511). `T:SettlingTests.cs` 10, `T:LevelTests.cs` 10 | The loop for the two steps of an instant | V1 settles after **each** event (384-396), so the order of events at one instant is visible. The prototype delivers events one by one too (`P:Sim.cs` 230-260). `Docs/v2.md` 118 and 430 ask for all changes of an instant first, then the wakes |
| **Delays** | | Delay per net, wake, sleep | V1's nets settle with no delay (`Sim:SimulationEngine.cs` 8-10). The prototype measures a delay per net (`P:Sim.cs` 113-143), delays the wake (`P:Bus.cs` 47) and moves grouped nets as one event (85-98). Read in the code, not reproduced: an ungrouped net with a rise delay longer than its fall delay stays high after a pulse shorter than the difference (`P:Sim.cs` 199, 244-245); grouped lines keep at most 8 changes under way (`P:Bus.cs` 9, 90) |
| **Compilation: build to nets** | `Sim:CompiledCircuit.cs`: union-find over holes, contacts, planted pins and wires (43-80, 339-374), stable numbering (82-103), held hole groups (105-147), links (168-209), wire length between two pins (272-314). `Sim:CircuitNets.cs`. `T:NetTests.cs` (6), `T:CableTests.cs` (5), `T:NetMapTests.cs` (4), `T:HeldHoleGroupTests.cs` (10), `T:PieceOfMetalTests.cs` (2) | The types it reads (`PartData`) and a test breadboard of the host's own | The prototype has no holes: `Wire` takes a list of pins and puts them in a chain (`P:Sim.cs` 84-110) |
| **Compilation: sorting nets** | | All of it: digital or solved, groups, delays and ringing, grouped buses, matrix order | Only the prototype does it (`P:Sim.cs` 113-143, 152-185; `P:Bus.cs` 54-83; `P:Solver.cs` 68-136). It is chosen by hand in part (`Wire(..., analog, ...)`, `P:Sim.cs` 90) and rewrites node numbers in place (179-180), so it cannot run twice |
| **Recompiling while running** | State kept by a part that stays in place (`Sim:SimulationEngine.cs` 160-345, 714-715). `T:LevelTests.cs` 52 and 73, `T:DriveCountTests.cs` (3), `T:ControlTests.cs` (3), `T:ShortCircuitTests.cs` 113 | Carrying the solver's state over (capacitor voltages, inductor currents) | The prototype builds once. V1 has no such state to carry |
| **Seed** | `Mod:SeededRandom.cs`, `tests/RetroComputer.Modding.Tests/SeededRandomTests.cs` (7, one freezes the algorithm) | Where the engine draws from it | The prototype has no seed |
| **Determinism** | `StateFingerprint` and its test (`Sim:SimulationEngine.cs` 571-633, `T:DeterminismTests.cs`), analyzer `modding/RetroComputer.Analyzers/` | The frozen values | They change with the engine. The prototype would not pass the analyzer: `DllImport` and mutable static state (`P:Native.cs` 19, 21-23) |
| **No allocation** | The method of `tests/RetroComputer.Allocation.Tests/SimulationEngineAllocationTests.cs` (5) | Its circuits | Grouped run of the prototype measured with `GetAllocatedBytesForCurrentThread` in `P:Program.cs` 147-148, with no assertion |

## What V1 does and the prototype does not

| Behaviour | V1 | Tests |
|---|---|---|
| **Contention**, `Z`, `X`, weak levels | Net values by strength (`Mod:NetValue.cs` 10-28, 52-120), conflicts and short reports (`Sim:SimulationEngine.cs` 1653-1703, 1745-1771). In the prototype the last drive wins (`P:Sim.cs` 199, 244-246) and a released line keeps its level (198-199; `P:Bus.cs` 41) | `T:ShortCircuitTests.cs` (7), `T:PinConflictTests.cs` (10), `T:PassiveTests.cs` (5) |
| **Heat** and chip burn-out | `Sim:ChipHeat.cs` 11-55; `Sim:PartSlot.cs` 214-298; one chip drawn by the seed (`Sim:SimulationEngine.cs` 1154-1176) | `T:HeatTests.cs` (15) |
| **Damaged chips** | `Sim:ChipHeat.cs` 63-76; `Sim:PartSlot.cs` 272-286, 545-583 | `T:DamagedChipTests.cs` (15) |
| Burn-out of elements (LED, resistor) | `Sim:SimulationEngine.cs` 1306-1412 | `T:BurnOutTests.cs` (14), `tests/RetroComputer.Modding.Tests/ElementOverloadTests.cs` (4) |
| Burn-out of supplies | `Sim:SimulationEngine.cs` 1184-1297 | `T:SupplyShortTests.cs` (12) |
| **Observers** (`IPartObserver`), which can also drive pins | `Sim:PartObserver.cs` 6-24; `Sim:SimulationEngine.cs` 442-447, calls at 393, 519, 932, 1012, 1447-1480 | `T:ObserverTests.cs` (4) |
| **Ground bounce** | `Mod:GroundBounce.cs` 26-57; `Sim:SimulationEngine.cs` 741-828, 886-925, 969-1006 | `T:GroundBounceTests.cs` (9), `tests/RetroComputer.Modding.Tests/GroundBounceTests.cs` (6) |
| Ringing that strikes an edge pin | `Sim:SimulationEngine.cs` 835-879 (the prototype finds ringing, `P:Sim.cs` 133-138, but has not set it off on a clock: `Docs/v2.md`, Still to prove) | `T:RingingTests.cs` (7) |
| **Seed**: floating input noise, damage, which chip burns | `Sim:SimulationEngine.cs` 116-127, 1168; `Sim:PartSlot.cs` 479, 574 | `T:SettlingTests.cs` 38 |
| Power on and off by the supply pins | `Sim:PartSlot.cs` 368-391; `Sim:SimulationEngine.cs` 1458-1474 | `T:PowerTests.cs` (6) |
| A part that throws stops the engine | `Sim:SimulationEngine.cs` 1485-1495 | `T:PartExceptionTests.cs` (3) |
| Controls changed without recompiling | `Sim:SimulationEngine.cs` 475-529 | `T:ControlTests.cs`, `T:PotentiometerEngineTests.cs` (4) |
| Probes told of each edge | `Sim:SimulationEngine.cs` 1025-1103 | `T:ProbeTests.cs` (5) |
| Non-volatile content, visual sums, time at 1 | `Sim:PartSlot.cs` 522-543, 592-605; `Sim:SimulationEngine.cs` 654-671 | `T:ContentTests.cs` (3), `T:VisualTests.cs` (2), `T:NetMapTests.cs` 45-76 |

## What stays open

- **Unit of simulated time.** Options: `long` in the queue and `double` inside the solver; `long` in a finer unit everywhere (in picoseconds it overflows after about 106 days of simulated time); `double` everywhere.
- **Where the solver's steps live.** In the same queue, as in the prototype, or as a "next instant" the loop compares with the queue, as V1 does for burn-outs (`Sim:SimulationEngine.cs` 368-383).
- **Contention with grouped buses.** A grouped line has one value and no drivers (`P:Bus.cs` 5-10, 85-92). Options: count drivers per bit; take a net out of its group when two chips can drive it; keep V1's per-net resolution for grouped lines too. None was measured.
- **Contention between a digital pin and a solved net.** V1's rule is in levels; a solver gives a voltage and currents. When a short is reported, and what heats a chip, are to be defined.
- **Ground bounce and ringing.** `Docs/v2.md` 86 proposes to keep ground bounce as a rule; line 361 says the tests that fix V1's values are reviewed one by one. Ringing by V1's formula or by the solver is not the same result.
- **Observers on grouped lines and sleeping chips.** V1 calls an observer after its part's chip is called; a sleeping chip is not called.
- **Order at one time.** V1's contract promises the order of scheduling (`Mod:IChipContext.cs` 64-72). I found no V1 test that names it; the frozen fingerprint covers it indirectly.
