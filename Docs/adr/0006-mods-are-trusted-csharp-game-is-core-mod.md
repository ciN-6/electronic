# Mods are trusted C# assemblies, and the game itself is the core mod

A **mod** adds a part as **data** (pins and their kinds, limits, footprint, package, grades, price) and a **C# class** that draws it and makes its chip, if it has one (ADR-0019), loaded into the game's process with `AssemblyLoadContext`. The game's own content is packaged the same way, as the `core` mod, loaded through the same loader and the same contract: if a chip of the game needs something, the contract must offer it to every mod.

Mods run in **full trust**. Installing one is installing a program, and the game says so when a mod is first enabled; there is no sandbox. Determinism, which the **seed** and replays depend on, is kept by convention: the contract hands a part simulated time and a random source drawn from the seed, and a Roslyn analyzer shipped with the contract forbids unseeded randomness, wall-clock time, files, network, threads and mutable static state. The game does not check this when it loads a mod.

## Contracts between mods

Added for V2. `Docs/Spec/v2.md` gives the form of the manifest and of the folders.

- **A mod builds on another through its contract**, a public assembly apart from its private one. The loader gives a mod the contracts of the host and of the mods it depends on, each loaded once, and never a private assembly.
- **A contract publishes extension points**, which its mod opens; other mods add items to them, in code or with data files. The first versions open only what the first slice uses.
- **Only a major version breaks a contract, before 1.0 as after.** A mod is accepted when the major version is the same and the minor version installed is at least the one it asks for. The host's contract for panels has a version of its own, because it follows Avalonia's.
- **The modder chooses the load order**, with `dependencies` and `loadAfter`; between two mods that do not name each other, their ids decide. Mods that name each other in a circle are refused.
- **An item has no prefix: its kind and its name are its identity.** `parts/lcd-8x1.json` in a mod changes the `parts/lcd-8x1.json` of a mod loaded before it.
- **Files of one item are merged, in load order.** Objects merge field by field, anything else is replaced, and `null` takes out, as in JSON Merge Patch (RFC 7396). Nothing marks a file as an override.
- **A mod loads whole or not at all.** Every mod registers, then each owner of an extension point checks what it received. A mistake in either pass refuses the mod and those that depend on it, and loading starts again without them.
- **The state a mod saves follows its own version**: it reads the state of any version with its major version, migrates that of an older major version, and counts as missing before that of a newer one.

## Considered options

- **Lua (KeraLua, native Lua 5.4)**: can be sandboxed, but a call costs a few hundred nanoseconds. A part on the bus is called once or twice per cycle, so one such part would take 10 to 50 % of the ~1 µs budget a cycle has at 1 MHz, and determinism (`math.random`, string hash seeds, `pairs` order) would have to be built.
- **MoonSharp**: pure C#, but about a microsecond per call because of heap-allocated values: too slow for a bus part.
- **WebAssembly (Wasmtime .NET)**: the best isolation, ~60 ns per call (10 to 15 % of a cycle per bus part), but native libraries per platform, an embedding outside Wasmtime's support tiers and C# to wasm still experimental.
- **Data only, no mod code**: safe, but a mod could never add a really new chip.
- **A generic bus mechanism in C# with scripted register callbacks**: cheap, but a path the game's own chips would not take, and it would forbid fine timing such as the tADS hazard window.
- **Ids prefixed with their mod**, as in V1 (`core.lcd-8x1`): two mods could never take the same name by accident. Refused by the author: a file that replaces another should simply have its name.
- **A mark on a file that changes only some fields**, a suffix such as `lcd-8x1.override.json` or a field: a file without it would replace the item whole, and a change to a missing item could be told from an incomplete item. Refused by the author: the second file is simply loaded after the first.
- **Lists merged by the id of their entries**: V1's data would keep its form, but the host would need a second rule and a way to take an entry out.
- **The exact minor version before 1.0**, as semver allows: safer while the contracts move, but every mod would have to be updated at each step.
- **Loading a mod without its bad items**: more content would survive, but a tech without its part, or a part without its tech, is harder to understand than a mod refused with a reason.

## Consequences

- A mod's part costs what a game part costs; there is no slow path, so a mod can add a RAM, a VIA or a CPU.
- A buggy or hostile mod can do anything the game can. An exception thrown by a mod's part switches its workbench off and names the mod, the part and the exception; an infinite loop hangs the game.
- Assemblies are never unloaded, as unloading is cooperative and fragile. Each **playthrough** chooses its mods (ADR-0022).
- Because mods may override any data of another mod, `core` included, and take content out, a playthrough can lose a part's definition or see its shape change. Everything unknown is kept unchanged and inert; a placed part that is unknown, whose shape no longer matches the one saved, or that a missing mod brought or changed (ADR-0005) becomes a **ghost part**, and its workbench cannot be switched on until it is removed or its mod is back.
- A refused mod's parts become ghost parts, and the mods that depend on it are refused too.
- Two mods that take the same name for two different things get one item that mixes both. The log shows it; nothing prevents it.
- A mod that replaces an item whole must set to `null` the fields it does not want.
- What a mod may want to change alone, such as a grade, is written by name in the data and not in a list, since a list is replaced whole.
- An id no longer says which mod brought an item, so a save must note it to name the mod that a ghost part or a game mode is missing.
- A test that looks for the ids of a mod in the program's sources must compare whole strings: ids such as `breadboard` or `wire` are ordinary words.
- The contract assembly, the analyzer and a `dotnet new` template ship with the game in a `modding/` folder; no package is published.

Amended in [Le contrat entre mods : manifeste, points d'extension, chargement](https://github.com/ciN-6/electronic/issues/11) and [Overrides : format, champs et fusion](https://github.com/ciN-6/electronic/issues/12).
