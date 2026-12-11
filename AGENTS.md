# AGENTS.md — Xpleria.LightFrame

Instructions for AI agents working in this repository.

## Shared files in `.ref/`

- `.ref/` is the private exchange area for the project owner and AI agents to share working files, results, and assets. It is **not** a documentation tree or a place for permanent project decisions.
- Only `.ref/README.md` is tracked. Everything else under `.ref/` is git-ignored; do not force-add handoff files or folder READMEs.
- Put each related handoff in its own descriptive folder and include a folder `README.md` (also ignored) explaining its contents, purpose, how long it is needed, and when it may be deleted. Avoid loose files at the `.ref/` root.
- Read a handoff README before using or deleting its files. Preserve owner-supplied source files unless the README's deletion condition is met or the owner directs otherwise. Do not put secrets or credentials there.

## Project-specific guidance

- Read the root `README.md` for the framework overview and `IDEA.md` for the project's high-level intent before making substantial changes.
- Read `agent-docs/README.md` and the relevant phase plan/progress documents before work on the modernization. These describe plans and status; verify implementation claims against the source and tests.
- The `docs/upgrade/` files are a frozen before-state snapshot and target specification. Do not casually rewrite their historical claims or checklists; consult `agent-docs/` for current implementation progress.
- Preserve unrelated working-tree changes. Do not commit, push, or publish unless the owner explicitly asks.
