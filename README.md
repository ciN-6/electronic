# Electronic

Code name of the game: an electronics workbench that accepts mods, and the game made of mods that runs on it.

So far the host loads mods, the program ships `core`, with its first parts, and `sandbox`, every part free and without limit, and tests refuse an object put in the wrong place. Start with `Docs/Spec/v2.md`: what the host is, how mods build on each other, and the first slice to build.

With the .NET 10 SDK, `dotnet build` builds everything and `dotnet test` runs the tests. `dotnet run --project src/Electronic.App` loads the mods, tells which loaded and opens the workbench, where the parts of `core` are placed and wired, free of charge; no current flows yet.

V1 is a separate repository, `6502-builder`. These documents were brought over from its commit `e469f04`, except `Docs/Spec/v2.md`, which was not committed there. Only the ADRs that `Docs/Spec/v2.md` or `AGENTS.md` cite are here; any other ADR number refers to V1.

The video transcripts that `Docs/Spec/scenarios.md` cites (`Docs/transcripts/`) stayed in V1.
