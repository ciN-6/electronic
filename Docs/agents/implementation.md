# Implementing a ticket

A **main ticket** is an implementation ticket the author asks for by itself. Its **sub-tickets** are its GitHub sub-issues. A `wayfinder:map` is not a main ticket: it follows **Wayfinding operations** in `issue-tracker.md`.

## Who does what

| Work | Model |
|---|---|
| Orchestrate: read the tickets, brief, merge, decide, check | `opus`, the main session itself |
| Write code and tests, resolve merge conflicts, fix review findings | `sonnet` subagents |
| Review | `opus` subagents |

When the main session runs on another model than Opus, ask the author to switch it before starting.

## A main ticket with sub-tickets

The sub-tickets are a **task graph**, and its **frontier** is every open sub-ticket whose blockers are all merged into the main ticket's branch.

1. **Read the graph.** Read the main ticket, every sub-ticket and their blocking links (`gh api repos/<owner>/<repo>/issues/<n>/sub_issues`, then `.../issues/<sub>/dependencies/blocked_by`). Done when every sub-ticket has its place in the graph; ask the author about a cycle or a missing requirement now.
2. **Create the main ticket's branch** from `main`, and claim the main ticket.
3. **Work the frontier.** Claim each sub-ticket of the frontier and give it one `sonnet` subagent, in its own worktree, on a branch of its own cut from the main ticket's branch. Run them in parallel, except those that touch the same files. The brief points to the ticket and to the documents to read, and says that the subagent ends on a commit with its tests green, without a review.
4. **Merge each finished sub-ticket** into the main ticket's branch: check its diff against its acceptance criteria, merge, run the full test suite, push. Then recompute the frontier and go back to step 3. Done when every sub-ticket is merged and the suite is green.
5. **Finish the main ticket**, as below.

The sub-tickets stay open until the main ticket's pull request is merged: only then is their work on `main`.

## Finishing a main ticket

This applies to every main ticket, with sub-tickets or without.

1. **Review the code**, once, over the whole branch: skill `code-review` from `main`, with the main ticket and its sub-tickets as the spec. One `sonnet` subagent fixes the findings. Done when each finding is fixed or answered with a reason, and the suite is green.
2. **Review the permanent specs**: `Docs/v2.md`, `CONTEXT.md`, every ADR in `Docs/adr/` and `Docs/scenarios.md`. Compare each with what the branch now does.
   - The text is out of date or silent: update it on the same branch.
   - The code contradicts a decision: ask the author which of the two changes.

   Done when each document is either updated or found still true.
3. **Open the pull request** from the main ticket's branch to `main`. Its body has `Closes #<n>` for the main ticket and for each sub-ticket, the outcome of the code review, and one line for each permanent spec: what changed, or "still true". The author merges it, which closes them all.
4. **Remove the worktrees and the branches** of the sub-tickets.
