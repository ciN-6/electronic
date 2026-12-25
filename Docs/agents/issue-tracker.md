# Issue tracker: GitHub

Issues and specs for this repo live as GitHub issues. Use the `gh` CLI for all operations.

## Conventions

- **Create an issue**: `gh issue create --title "..." --body "..."`. Use a heredoc for multi-line bodies. Then add it to the board: see **Project board**.
- **Read an issue**: `gh issue view <number> --json title,body,labels,comments` (`--comments` alone prints the comments without the body).
- **List issues**: `gh issue list --state open --json number,title,body,labels,comments --jq '[.[] | {number, title, body, labels: [.labels[].name], comments: [.comments[].body]}]'` with appropriate `--label` and `--state` filters.
- **Comment on an issue**: `gh issue comment <number> --body "..."`
- **Apply / remove labels**: `gh issue edit <number> --add-label "..."` / `--remove-label "..."`
- **Close**: `gh issue close <number> --comment "..."`, only for an issue whose resolution changes no file. When it does, the merge closes the issue: see **Resolve** below.

Infer the repo from `git remote -v`; `gh` does this automatically when run inside a clone.

## Project board

Every issue of this repo is on the author's [project 5](https://github.com/users/ciN-6/projects/5), owner `ciN-6`. The board is shared with V1 (`6502-builder`): touch only the items of this repo.

- **Add an issue**, right after creating it: `gh project item-add 5 --owner ciN-6 --url <issue-url>`. *Why:* nothing guarantees that the board picks up this repo's issues by itself. Adding an issue that is already there changes nothing.
- **Status** is `Todo`, `In progress` or `Done`. Set `In progress` when work on the issue starts:

  ```sh
  item=$(gh project item-add 5 --owner ciN-6 --url <issue-url> --format json --jq .id)
  gh project item-edit --project-id PVT_kwHOAKbQhM4BvpBz --id "$item" \
    --field-id PVTSSF_lAHOAKbQhM4BvpBzzhtofcY --single-select-option-id 47fc9ee4
  ```

  Option ids: `Todo` `f75ad846`, `In progress` `47fc9ee4`, `Done` `98236657`.
- **Never set `Done` by hand**: the board's workflows link it to closing the issue, and an issue closes only as **Resolve** says.
- **Triage roles stay labels**: the board's status does not replace them.
- **List this repo's items**: `gh project item-list 5 --owner ciN-6 --limit 1000 --format json --jq '.items[] | select(.content.repository=="ciN-6/electronic") | "\(.status) #\(.content.number) \(.title)"'`.

## Pull requests as a triage surface

**PRs as a request surface: no.** _(Set to `yes` if this repo treats external PRs as feature requests; `/triage` reads this flag.)_

When set to `yes`, PRs run through the same labels and states as issues, using the `gh pr` equivalents:

- **Read a PR**: `gh pr view <number> --comments` and `gh pr diff <number>` for the diff.
- **List external PRs for triage**: `gh pr list --state open --json number,title,body,labels,author,authorAssociation,comments` then keep only `authorAssociation` of `CONTRIBUTOR`, `FIRST_TIME_CONTRIBUTOR`, or `NONE` (drop `OWNER`/`MEMBER`/`COLLABORATOR`).
- **Comment / label / close**: `gh pr comment`, `gh pr edit --add-label`/`--remove-label`, `gh pr close`.

GitHub shares one number space across issues and PRs, so a bare `#42` may be either: resolve with `gh pr view 42` and fall back to `gh issue view 42`.

## When a skill says "publish to the issue tracker"

Create a GitHub issue and add it to the board.

## When a skill says "fetch the relevant ticket"

Run `gh issue view <number> --comments`.

## Wayfinding operations

Used by `/wayfinder`. The **map** is a single issue with **child** issues as tickets.

- **Map**: a single issue labelled `wayfinder:map`, holding the Notes / Decisions-so-far / Fog body. `gh issue create --label wayfinder:map`.
- **Child ticket**: an issue linked to the map as a GitHub sub-issue (`gh api` on the sub-issues endpoint). Where sub-issues aren't enabled, add the child to a task list in the map body and put `Part of #<map>` at the top of the child body. Labels: `wayfinder:<type>` (`research`/`prototype`/`grilling`/`task`). Once claimed, the ticket is assigned to the driving dev.
- **Blocking**: GitHub's **native issue dependencies**, the canonical, UI-visible representation. Add an edge with `gh api --method POST repos/<owner>/<repo>/issues/<child>/dependencies/blocked_by -F issue_id=<blocker-db-id>`, where `<blocker-db-id>` is the blocker's numeric **database id** (`gh api repos/<owner>/<repo>/issues/<n> --jq .id`, _not_ the `#number` or `node_id`). GitHub reports `issue_dependencies_summary.blocked_by` (open blockers only, the live gate). Where dependencies aren't available, fall back to a `Blocked by: #<n>, #<n>` line at the top of the child body. A ticket is unblocked when every blocker is closed.
- **Frontier query**: list the map's open children, drop any with an open blocker or an assignee; first in map order wins:

  ```sh
  gh api repos/<owner>/<repo>/issues/<map>/sub_issues --paginate \
    --jq '.[] | select(.state=="open" and .issue_dependencies_summary.blocked_by==0 and (.assignees|length)==0) | "\(.number) \(.title)"'
  ```

  Without sub-issues, scope `gh issue list --state open` to the map's task list and read the `Blocked by` line.
- **Claim**: `gh issue edit <n> --add-assignee @me`, the session's first write; then set its board status to `In progress`.
- **Resolve**: the ticket closes only once its work is on `main`, so an open ticket is the only tracking unmerged work needs.
  1. `gh issue comment <n> --body "<answer>"`.
  2. If the resolution changes files (`CONTEXT.md`, an ADR, research notes), open the PR with `Closes #<n>` in its body and merge it: the merge closes the ticket. Otherwise `gh issue close <n>`.
     **One ticket, one branch, one PR**, except the sub-tickets of an implementation ticket, which share its PR (see `implementation.md`). Never commit a ticket's resolution onto another ticket's branch or into its PR, even when both touch the same document: the author reviews and merges each decision on its own. When the files to change exist only on another ticket's unmerged branch, branch from it and open a PR **stacked** on it (`gh pr create --base <that-branch>`), to merge after it. `Closes #<n>` fires only once the PR targets `main`: GitHub retargets it when the base branch is merged and deleted; otherwise close the ticket by hand after the merge.
  3. Append a context pointer (gist + link) to the map's Decisions-so-far.
