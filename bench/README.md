# bench

The measures of speed, in Release.

**Goes here**

- The benchmarks of the engine and of whole builds.

**Does not go here**

- The tests on allocation: `tests/Electronic.Allocation.Tests`.
- The builds measured: `tests/Electronic.Integration.Tests`, which proves that they work.

## The hard-wired NOP

`Electronic.Benchmarks` runs the build of the first slice, a W65C02S reading `NOP` with three LEDs on A0 to A2, clocked at 1 MHz by a part of its own, with the Career's validation judging the count all along: the trial tech's threshold is put out of reach, so that it never succeeds. From the root of the repository, with nothing heavy running beside it:

```
dotnet run -c Release --project bench/Electronic.Benchmarks
```

It takes about 20 seconds and prints the clock speed the computer keeps up with. **It passes at 1 MHz or more on the author's computer** (ADR-0028). When the command has just built the program, the first measures may be slower: run it again and keep the second. The CI does not run it: its machines are shared.
