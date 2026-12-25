---
status: superseded by ADR-0010
---

# Godot 4 + C# on the desktop, with a pure C# simulation core

The game is rewritten from vanilla JavaScript in the browser to a Godot 4 desktop game in C#, because the author reads C# best and wants a lightweight engine where graphics are drawn by code, with no art assets. Godot 4 cannot export C# projects to the web (checked December 2026), so the game gives up the GitHub Pages link and ships desktop builds instead. To limit the lock-in, everything that is not view or input (the CPU, the chips, the net analysis, research and validation) lives in a C# library with no dependency on Godot, testable with plain `dotnet test`. If Godot ever exports C# to the web, the core does not change.

## Considered options

- **Godot 4 + GDScript on the web**: keeps the browser link, gives up C#.
- **C# without Godot, on the web** (.NET WebAssembly and a canvas): keeps the web and C#, gives up the editor and engine.
- **Go compiled to WebAssembly**: the first candidate; dropped once Godot was preferred.
- **Unity**: known to the author, rejected as too heavy.

## Consequences

- Saves are local files, not browser storage.
- Distribution moves to downloadable builds (itch.io or GitHub releases, still to be decided).
