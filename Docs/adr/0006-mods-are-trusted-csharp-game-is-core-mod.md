# Mods are trusted C# assemblies, and the game itself is the core mod

A **mod** adds a part as **data** (pins and their kinds, limits, footprint, package, grades, price) and a **C# class** that implements the chip interface, loaded into the game's process with `AssemblyLoadContext`. The game's own content is packaged the same way, as the `core` mod, loaded first through the same loader and the same contract: if a chip of the game needs something, the contract must offer it to every mod.

Mods run in **full trust**. Installing one is installing a program, and the game says so when a mod is first enabled; there is no sandbox. Determinism, which the **seed** and replays depend on, is kept by convention: the contract hands a part simulated time and a random source drawn from the seed, and a Roslyn analyzer shipped with the contract forbids unseeded randomness, wall-clock time, files, network, threads and mutable static state. The game checks nothing when it loads a mod.

## Considered options

- **Lua (KeraLua, native Lua 5.4)**: can be sandboxed, but a call costs a few hundred nanoseconds. A part on the bus is called once or twice per cycle, so one such part would take 10 to 50 % of the ~1 µs budget a cycle has at 1 MHz, and determinism (`math.random`, string hash seeds, `pairs` order) would have to be built.
- **MoonSharp**: pure C#, but about a microsecond per call because of heap-allocated values: too slow for a bus part.
- **WebAssembly (Wasmtime .NET)**: the best isolation, ~60 ns per call (10 to 15 % of a cycle per bus part), but native libraries per platform, an embedding outside Wasmtime's support tiers and C# to wasm still experimental.
- **Data only, no mod code**: safe, but a mod could never add a really new chip.
- **A generic bus mechanism in C# with scripted register callbacks**: cheap, but a path the game's own chips would not take, and it would forbid fine timing such as the tADS hazard window.

## Consequences

- A mod's part costs what a game part costs; there is no slow path, so a mod can add a RAM, a VIA or a CPU.
- A buggy or hostile mod can do anything the game can. An exception thrown by a mod's part switches its workbench off and names the mod, the part and the exception; an infinite loop hangs the game.
- Assemblies are never unloaded, as unloading is cooperative and fragile. Each **career** chooses its mods, and opening a career whose mods differ from those loaded restarts the game on that career.
- Because mods may override any data of another mod, `core` included, and take content out, a career can lose a part's definition or see its shape change. Everything unknown is kept unchanged and inert; a placed part that is unknown or whose shape no longer matches the one saved becomes a **ghost part**, and its workbench cannot be switched on until it is removed or its mod is back.
- The contract is versioned with semver: a mod built for another major version is refused, its parts become ghost parts and the mods that depend on it are refused too.
- The contract assembly, the analyzer and a `dotnet new` template ship with the game in a `modding/` folder; no package is published.
