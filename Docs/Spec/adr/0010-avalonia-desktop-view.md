# Avalonia for the view, on the desktop only

Supersedes ADR-0001's choice of Godot; its pure C# core stands. The architecture had reduced the view to a shell: everything else is plain C# with no engine. What was left for Godot (a window, input, zoom, drawing by code, particles, sound, export) did not pay for what it cost a game made mostly of interface, the Desktop above all. A prototype of the same circuit in Avalonia drew the Build and its electrical state at 60 frames per second, zoomed without blur, and smoked a shorted part. It also gave the Desktop real controls (an Editor with 6502 highlighting through AvaloniaEdit, lists, texts that re-translate themselves), tested the view in xUnit with no window, and published a 43.5 MB single-file executable with `dotnet publish`. So the view is an Avalonia application (MIT), built, tested and shipped with the .NET SDK alone.

The game stays a desktop game. The same view runs in a browser through WebAssembly, but everything then shares the page's thread: the simulation, measured at 2× slower per cycle in AOT and about 4× slower in usable throughput, stops almost entirely in a background tab, and .NET 10's WebAssembly threads are still experimental.

## Considered options

- **Keep Godot 4** (ADR-0001): particles, shaders, sound and a scene editor built in. But the Desktop has to be built from game controls, the view is tested only through a home-made scenario runner, and Godot brings 1.2 GB of export templates, a solution file required for C# exports, an editor Debug about 4× slower, a dedicated export CI and no C# web export.
- **Avalonia with a browser build**: same code, a web link back. Rejected for the single-thread limits above; the desktop build loses nothing by it.

## Consequences

- Sprites and switching screens are as easy as in Godot; sound is not built in and needs a .NET audio library, chosen in its own research ticket.
- Mods are loaded as assemblies that may call any runtime API (ADR-0006), so the game is published self-contained and **untrimmed** (about 107 MB measured on the prototype); the 43.5 MB trimmed build does not apply.
- If the view ever has to change toolkit again, only the view project changes.
