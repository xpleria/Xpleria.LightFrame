# `.ref` collaboration area

`.ref/` is a private, git-ignored exchange area for the project owner and AI agents to share working files, results, and assets. **Only this root `README.md` is tracked.** Do not add its contents to commits; the exception exists so collaborators can discover the rules.

## Organizing shared files

- Put each related handoff in its own descriptive, lowercase-hyphenated folder.
- Add a `README.md` inside every handoff folder. These folder READMEs are intentionally untracked and should explain what the files are, who/what they are for, how long they are needed, and when they may be deleted.
- Keep files together with their handoff README; avoid loose files at the `.ref/` root.
- Preserve useful source filenames and formats; do not put secrets or credentials here.
- Before deleting a handoff, check its README and confirm its deletion condition is met.

## Current handoffs

- [`docs-lifecycle/`](docs-lifecycle/README.md) — project-agnostic prompt supplied for the future documentation lifecycle migration. Keep it available until that migration is explicitly resumed/completed; do not execute the migration as part of organizing `.ref/`.
