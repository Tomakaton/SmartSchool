# SmartSchool — Repository Guidelines

Shared rules for all projects in this repository. For stack-specific conventions, see:
- **Backend (.NET / ASP.NET Core / EF Core):** [backend/AGENT.md](backend/AGENT.md)
- **Frontend (React / TypeScript / Vite):** [frontend/AGENT.md](frontend/AGENT.md)

---

## Git & Commit Workflow

- **Do not stage or commit automatically:** Never run `git add` or `git commit` unless the user explicitly asks to commit. Leave changes unstaged and provide a suggested commit message.
- **Keep commits small and focused:** Split work into logical, single-purpose commits (e.g., entities/migrations, service + endpoints, refactors, bug fixes).
- **Conventional commit messages:** Use `feat(<scope>): ...`, `fix(<scope>): ...`, `refactor(<scope>): ...`, `test(<scope>): ...`, `docs(<scope>): ...`.

## General Code Quality

- Prefer clear, descriptive names for files, classes, methods, and variables over terse abbreviations.
- Keep functions/methods concise and flat; extract private helpers when logic is repeated or grows hard to follow.
- Add tests where they cover real business rules, edge cases, and integration boundaries — avoid boilerplate tests.
