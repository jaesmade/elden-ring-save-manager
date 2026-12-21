# Git workflow for AI agents

In every session, read the [git-commit skill](.agents/skills/git-commit/SKILL.md) before the first commit and follow it for every commit in this repository.

## Commit conventions

- Keep each commit atomic. Separate unrelated refactoring and formatting.
- Use `<type>(<scope>): <summary>`. The scope is optional. Use a noun naming the affected area, such as `auth` or `api`, and avoid issue numbers as scopes.
- Aim for 50 characters or fewer in the subject, with a hard limit of 72. Use the imperative mood and omit the final period.
- Separate the body with a blank line and wrap it at about 72 characters. Explain why the change matters and any trade-offs. Include relevant issue references in the body or trailers.
- Mark breaking changes (SemVer MAJOR) with `!` before the colon, a `BREAKING CHANGE:` footer, or both. Example: `feat(api)!: drop legacy tokens`.
- Protect shared and public history. Only amend or interactively rebase private local commits when explicitly requested, as a separate history cleanup task.

| Core type | Use |
| --- | --- |
| `feat` | New feature (SemVer MINOR) |
| `fix` | Bug fix (SemVer PATCH) |
| `refactor` | Restructuring without behavior changes |
| `perf` | Performance improvement |
| `docs` | Documentation only |
| `style` | Formatting, whitespace, or lint-style edits |
| `test` | Adding or updating tests |
| `build` | Build system or dependency changes |
| `ci` | CI/CD pipeline changes |
| `chore` | Routine maintenance, including tooling and ignore files |
