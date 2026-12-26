# Electronic.App.Tests

The tests of the program's own project: what it says at start and, through `Avalonia.Headless` with no window, the interface.

**Goes here**

- The report of a start, the texts of the program and their formatting.
- Workbench, drawers, main menu, languages, palettes. The workbench is driven with the mouse and the keyboard over a stepped logic (`Ui`, `SteppedLogic`), or over one that only keeps the commands and shows what the test says (`FakeLogic`), on parts written in code.
- The window with the shipped mods, loaded from the program's output: the Parts list, the build of the first slice wired by gestures, and a Career played through the panels of `core`. `ELECTRONIC_CAPTURE_DIR=<folder>` saves a picture of each.

**Does not go here**

- What a panel of `core` does with no window, such as its search: `Core.Tests`.
- What needs the real `core` and no window: `Electronic.Integration.Tests`.
