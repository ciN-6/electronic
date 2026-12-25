# tests

The tests. Nothing here ships.

**Goes here**

- One folder `<Project>.Tests` for each project; its test project comes with its first test.
- The tests that cover several projects: architecture, integration, allocation.
- `mods/`, the test mods.
- `Shared/`, source files that several test projects compile: the root of the repository, running `dotnet`, a temporary folder.

**Does not go here**

- Measures of speed: `bench/`.
- The part test bench, which modders receive: `modding/Electronic.Contract.Testing`.
