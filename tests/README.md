# tests

The tests. Nothing here ships.

**Goes here**

- One folder `<Project>.Tests` for each project; its test project comes with its first test.
- The tests that cover several projects: architecture, integration, allocation.
- `mods/`, the test mods.
- `fetch-tests.sh`, which downloads the reference tests of the W65C02S into `data/`, never committed. A test whose data is missing fails and says so.
- `Shared/`, source files that several test projects compile: the root of the repository, running `dotnet`, a temporary folder, a clock moved by hand.

**Does not go here**

- Measures of speed: `bench/`.
- The part test bench, which modders receive: `modding/Electronic.Contract.Testing`.
