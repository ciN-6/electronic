# Implementing a ticket

A **main ticket** is an implementation ticket the author asks for by itself. Its **sub-tickets** are its GitHub sub-issues. A `wayfinder:map` is not a main ticket: it follows **Wayfinding operations** in `issue-tracker.md`.

## Who does what

| Work | Model |
|---|---|
| Orchestrate: read the tickets, brief, build the stack, decide, check | `opus`, the main session itself |
| Write code and tests, resolve rebase conflicts, fix review findings | `sonnet` subagents |
| Review | `opus` subagents |

When the main session runs on another model than Opus, ask the author to switch it before starting.

## The stack

A main ticket is delivered as one **stack** of pull requests, made with `gh stack` (`gh extension install github/gh-stack`): one layer for each sub-ticket, each based on the one below, the bottom one on `main`.

```text
main <- feature/41-pin-groups <- feature/42-breadboard <- doc/40-permanent-specs
        sub-ticket 41            sub-ticket 42            main ticket 40
```

- A stack is a line: two sub-tickets that do not depend on each other still sit one above the other.
- Only the orchestrator runs `gh stack`; subagents commit on their own branch.
- Run `gh stack add` from the worktree of the top layer. *Why:* a new branch starts from the current commit, so from `main` it would miss the layers below; and with two stacks in the clone, `gh stack` cannot tell from `main` which one is meant (exit code 6).
- Run `gh stack rebase --upstack` from the worktree of the layer that changed, with every worktree of the stack clean and idle. On a conflict (exit code 3), a `sonnet` subagent resolves and stages the files in the worktree the message names; then `gh stack rebase --continue`.
- Pass every argument, since a bare command may open a prompt and wait for ever: `gh stack init <branch>`, `gh stack add <branch>`, `gh stack submit --auto`, `gh stack view --json`. `gh stack <command> --help` gives the rest.
- The pull requests stay **drafts** until both reviews are done.

A main ticket with no sub-ticket is one layer. Give it more when it holds several concerns, each worth reading alone.

## A main ticket with sub-tickets

The sub-tickets are a **task graph**, and its **frontier** is every sub-ticket not yet in the stack whose blockers all are.

1. **Read the graph.** Read the main ticket, every sub-ticket and their blocking links (`gh api repos/<owner>/<repo>/issues/<n>/sub_issues`, then `.../issues/<sub>/dependencies/blocked_by`). Done when every sub-ticket has its place in the graph; ask the author about a cycle or a missing requirement now.
2. **Work the frontier.** Claim the main ticket, then each sub-ticket of the frontier, and give each sub-ticket one `sonnet` subagent, in its own worktree, on its own branch cut from the top of the stack (from `main` at first). Run them in parallel, except those that touch the same files. The brief points to the ticket and to the documents to read, and says that the subagent ends on a commit with its tests green, without a review.
3. **Stack each finished sub-ticket**, one at a time: check its diff against its acceptance criteria, rebase its branch on the top of the stack, run the full test suite, then `gh stack init` (the first) or `gh stack add` (the others) and `gh stack submit --auto`. Set the title and the body with `gh pr edit`; the body starts with `Closes #<sub-ticket>`. Then recompute the frontier and go back to step 2. Done when every sub-ticket is a layer and the suite is green at the top.
4. **Finish the main ticket**, as below.

## Finishing a main ticket

This applies to every main ticket, with sub-tickets or without.

1. **Review the code**, once, over the whole stack: skill `code-review` from `main` to the top, with the main ticket and its sub-tickets as the spec. One `sonnet` subagent fixes each finding in the layer that owns the code; then rebase the layers above it and `gh stack push`. Done when each finding is fixed or answered with a reason, and the suite is green at the top.
2. **Review the permanent specs**: `Docs/v2.md`, `CONTEXT.md`, every ADR in `Docs/adr/` and `Docs/scenarios.md`. Compare each with what the stack now does.
   - The text is out of date or silent: update it in a last layer, on a branch named after the main ticket.
   - The code contradicts a decision: ask the author which of the two changes.

   Done when each document is either updated or found still true.
3. **Hand the stack over.** The top pull request also has `Closes #<main ticket>`, the outcome of the code review, and one line for each permanent spec: what changed, or "still true". Then `gh stack submit --auto --open` marks every pull request ready. The author reads them from the bottom up and merges from the top one, which merges those below with it.
4. **After the merge**, check that the main ticket and every sub-ticket are closed, and close by hand any that is not. Remove the subagents' worktrees, then `gh stack sync --prune` removes the merged branches.
