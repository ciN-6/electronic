# Electronic

Code name of the game: an electronics workbench that accepts mods, and the game made of mods that runs on it.

So far the host loads mods and runs what is wired: with `core`, the first parts and a W65C02S, and `sandbox`, every part free and without limit, the processor reads `NOP` and counts on three LEDs. Start with `Docs/Spec/v2.md`: what the host is, how mods build on each other, and the first slice to build.

With the .NET 10 SDK, `dotnet build` builds everything and `dotnet test` runs the tests, once `sh tests/fetch-tests.sh` has downloaded the reference tests of the processor. `dotnet run --project src/Electronic.App` loads the mods, tells which loaded and opens the workbench, where the parts of `core` are placed, wired and switched on, free of charge. `bench/README.md` says how to measure its speed.

V1 is a separate repository, `6502-builder`. These documents were brought over from its commit `e469f04`, except `Docs/Spec/v2.md`, which was not committed there. Only the ADRs that `Docs/Spec/v2.md` or `AGENTS.md` cite are here; any other ADR number refers to V1.

The video transcripts that `Docs/Spec/scenarios.md` cites (`Docs/transcripts/`) stayed in V1.
