## Before writing code

Read `Docs/Spec/v2.md`: what the program owns, where each kind of object goes, what is left to mods, how mods build on each other, and the first slice. Terms come from `CONTEXT.md`, reasons from `Docs/adr/`. ADR-0006 is V1's and awaits the rest of its amendment: where it disagrees with `Docs/Spec/v2.md`, `Docs/Spec/v2.md` wins.

V1 is the repository `6502-builder`, beside this one. Code is brought over from it piece by piece, when a step needs it, with its tests; the commit message names the V1 commit it came from.

## Rules

Each rule says why. `tests/Electronic.Architecture.Tests` and `tools/Electronic.Structure` enforce where projects, and the types and data of `Core`, may go, and keep the folders of `Core` apart (`Docs/Spec/v2.md`, "Projects and dependencies"). Of the rules below, the architecture tests check that no project but `Core.Tests` references `Core`, that `src/` names no mod and that no test waits on the wall clock. `Electronic.Analyzers` refuses what is not deterministic in the engine and in `Core`, its panels excepted, and `tests/Electronic.Allocation.Tests` checks that the simulation loop allocates nothing.

- **Glossary words, verbatim.** Use the `CONTEXT.md` terms as written in code, comments and commits. A new domain term goes into `CONTEXT.md` first. *Why:* tickets, code and docs share one language.
- **English** for code, comments, commits and ADRs; **French** for tickets.
- **Texts that teach stay in the workshop.** Tech explanations, Hints and Datasheets never mention Ben Eater or his videos, nor that the player is in a game or a simulation. State a limit as a fact about the build, or leave it to `Docs/`. *Why:* the author wants them to read as a real workshop's documents.
- **Test first** (skill `tdd`), the view included. *Why:* everything runs under `dotnet test`, the view through `Avalonia.Headless` with no window.
- **The program knows no mod.** No id of a part, panel, tech or validation in the code of `src/`. *Why:* the program is a platform, and the game is a mod like any other.
- **Mods go through contracts.** A mod uses only the host's contracts and those of the mods it depends on, never another mod's private assembly; when a contract lacks something, extend the contract. *Why:* any mod must be able to do whatever the game's mods do (ADR-0006).
- **The logic thread speaks in keys.** Emit message keys and typed arguments; the presentation and the view translate and format. *Why:* switching language re-translates everything already shown.
- **The simulation loop is allocation-free and LINQ-free.** Allocate at recompilation only. *Why:* the garbage collector pauses every managed thread, the UI thread included; the CI checks it.
- **Tests never wait on the wall clock.** A test advances simulated time or steps the logic (`Ui.Until` in the view tests, hand clocks elsewhere); in a view test the logic is `new SteppedLogic()`, never `StartLogicThread()` or a real `LogicThread`; no `Thread.Sleep`, no timeout loop on `DateTime` or `Stopwatch`. *Why:* a slow CI runner turns a wall-clock wait into a failure that has nothing to do with the code; an architecture test enforces it. A real logic thread runs on the wall clock, and `Ui.Until` only moves the simulated one, so it cannot wait for that thread.
- **Deterministic parts.** Take time and randomness from the contract (simulated time, the seeded source). *Why:* replaying a seed and comparing records depend on it.
- **Save format changes ship with a migration** and an old-version file in the tests, from the first published release (the first `v*` tag) on. Before it, the format changes freely: no player has a playthrough to keep. *Why:* playthroughs must survive every update (ADR-0005).
- **Measure speed on a Release build.** *Why:* Debug turns off JIT optimisations.
- **The project's documentation lives in `Docs/Spec/`**: what the project is made of and how each object is defined. Decisions go in `Docs/adr/`, and the guide for those who make mods without this repository in `Docs/modding/`; `Docs/Spec/README.md` says what belongs there. *Why:* one folder to keep true, apart from notes that keep their date.
- **Every change reaches `main` through a pull request.** Work on a branch, push it, open a PR; the author merges it. GitHub refuses a direct push to `main`, for everyone. *Why:* the author reviews each change on its own before it lands.
- **An assigned issue goes `In progress` at once.** When the author gives you an issue to work on, set its status on the project board to `In progress` before any other work on it, with the commands of `Docs/agents/issue-tracker.md` ("Project board"). *Why:* the board shows the author which tickets are taken.
- **Name a branch `<type>/<issue number>-<subject>`**, where the type is `feature`, `doc` or `fix` and the subject is a few English words joined by hyphens: `fix/42-led-polarity`. With no issue yet, create it first; rename a branch a tool named by itself before pushing it. *Why:* the name alone leads to the ticket.
- **Implementation is orchestrated.** Asked to implement a ticket, with sub-tickets or not, follow `Docs/agents/implementation.md`: the main session orchestrates on Opus, `sonnet` subagents write the code and the tests, each sub-ticket is one pull request of a stack made with `gh stack`, and the code and the permanent specs are reviewed once, at the end, before the main ticket closes. *Why:* the most expensive model decides and checks, a cheaper one types; and the specs stay true only if each main ticket checks them.
- **Name the model of every subagent**, the cheapest that fits its task: `haiku` to read, search and summarise; `sonnet` to implement a ticket, merge a branch or fix review findings; `opus` for reviews, design calls and hard debugging. *Why:* a subagent with no model inherits its caller's, usually the most expensive.
- **Toolchain:** the .NET 10 SDK installed on the machine, version fixed by `global.json`; plain `dotnet` commands, after `sh tests/fetch-tests.sh` once in each clone or worktree, for the reference tests of the processor. *Why:* one toolchain builds, tests and publishes everything (ADR-0010).

## Agent skills

### Issue tracker

Issues live in this repo's GitHub Issues, managed with the `gh` CLI, and every issue goes on the [project board](https://github.com/users/ciN-6/projects/5). See `Docs/agents/issue-tracker.md`.

### Triage labels

The five canonical roles, each label named after its role. See `Docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `CONTEXT.md` at the repo root and ADRs in `Docs/adr/`. See `Docs/agents/domain.md`.
