# Electronic.Architecture.Tests

The rules on where each kind of object goes (`Docs/Spec/v2.md`, "Projects and dependencies").

**Goes here**

- The references allowed between projects, and Avalonia.
- The place of the types and data of `Core`.
- `Core.Rules` names no part, the `.axaml` files of a folder of `Core` name no other folder, and `Core` is built with `Electronic.Structure`.
- No id of a mod in `src/`, no wait on the wall clock in the tests.
- The determinism analyzer on the engine and `Core`, and nothing that silences it there.
- For each rule, an object put in the wrong place on purpose.

**Does not go here**

- The behaviour of the program.
