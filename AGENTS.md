# Git workflow for AI agents

These instructions apply to the entire ERSM repository.

## Commit cadence

- Commit locally after each completed feature, fix, or independently verifiable milestone. Make the commit before starting the next unit of work.
- For a large feature, split the work into smaller, working milestones. Keep related implementation and tests together. Avoid bundling unrelated changes or committing every file separately.
- Before each commit, inspect `git status` and the diff. Run the relevant checks, stage only the paths or hunks for this milestone, and review `git diff --cached` and `git diff --cached --check`.
- Preserve unrelated user changes, including staged changes. Never commit personal saves, backups, credentials, or build output.
- Verify each commit with `git log -1 --oneline` and `git status --short`. If a check or commit fails, resolve the issue or report the blocker. Do not bypass hooks.
- Keep commits local unless the user requests a push.

## Maintain the change history

- Update [CHANGELOG.md](CHANGELOG.md) in the same commit as each completed feature, fix or milestone. Put the newest dated entry first under **Unreleased**. Group related changes under one milestone heading.
- Describe what changed, how it was verified and any limits that matter to players or developers. Call out changes to save compatibility, backup retention or recovery. Keep future work in [PLAN.md](PLAN.md).
- Reference existing commits when useful. A new entry does not need its own commit hash.
- When publishing a release, move its entries under the actual version and release date. Leave **Unreleased** at the top for the next changes.

## Commit messages

Use exactly `initial commit` for the first commit in repository history. Do not repeat it on new branches or in new sessions.

For all subsequent commits, use `<type>: <short imperative summary>`. Choose the lowercase type that describes the primary change.

| Type | When to use it |
| --- | --- |
| `feat` | Add a feature for users or libraries. |
| `fix` | Correct a bug. |
| `refactor` | Restructure code without changing external behavior or fixing a bug. |
| `docs` | Change documentation only. |
| `style` | Change formatting, whitespace, or punctuation without affecting logic. |
| `perf` | Improve performance. |
| `test` | Add or update tests. |
| `chore` | Maintain build scripts, dependencies, or tooling. |

### Examples

- `feat: display character slots for the selected Steam profile`
- `fix: ignore stale data in inactive slots`
- `test: cover duplicate character names`
- `docs: explain how to restore a checkpoint`
