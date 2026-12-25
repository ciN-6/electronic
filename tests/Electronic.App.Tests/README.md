# Electronic.App.Tests

The tests of the program's own project: what it says at start and, through `Avalonia.Headless` with no window, the interface.

**Goes here**

- The report of a start, the texts of the program and their formatting.
- Workbench, drawers, main menu, languages, palettes. The workbench is driven with the mouse and the keyboard over a stepped logic (`Ui`, `SteppedLogic`), or over one that only keeps the commands and shows what the test says (`FakeLogic`), on parts written in code.
- One picture of the window with the shipped mods, loaded from the program's output: `ELECTRONIC_CAPTURE_DIR=<folder>` saves it.

**Does not go here**

- The panels of `core`: `Core.Tests`.
- What needs the real `core` beyond that picture: `Electronic.Integration.Tests`.
