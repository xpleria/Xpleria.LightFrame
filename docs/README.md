# Documentation Structure

This `docs` folder holds all documentation for Light Frame, split into four
audiences. Each subfolder is self-contained and targets a different reader.

```
docs/
├── internal/     Journal and internal notes (team-only)
├── developers/   Best practices + code-level docs for contributors
├── agents/       Embeddings-friendly JSON for AI agents
└── consumers/    Usage docs for people integrating the library
```

## internal/

Working notes for the team maintaining Light Frame. Not intended for
external readers.

- `journal.md` — running log of decisions, changes, and progress
- Additional internal notes may be added here over time (design
  discussions, meeting notes, open questions, etc.)

## developers/

For engineers who work on or contribute to Light Frame itself. Explains the
code from the library author's point of view: internals, conventions, and
the reasoning behind design decisions.

- `best-practices.md` (and similar top-level files) — conventions and
  things to keep in mind when writing code for different parts of the
  project (e.g. modules, components, config, SignalR integration)
- A file structure that mirrors `src/`, so each project/folder in the code
  has a matching doc describing it internally, e.g.:

```
developers/
├── best-practices.md
├── Xpleria.LightFrame/
│   ├── Config.md
│   ├── DependencyInjection.md
│   ├── ServiceHosting.md
│   └── ...
├── Xpleria.LightFrame.Abstractions/
│   └── ...
├── Xpleria.LightFrame.Web/
│   ├── SignalR.md
│   ├── Mvc.md
│   └── ...
└── ...
```

## agents/

Machine-oriented documentation describing the project for AI agents and
embeddings-based retrieval. Structured JSON rather than prose.

- One JSON file (or a small set of them) per concept/module, optimized for
  chunking and embedding rather than human reading
- Content should stay close to the developer docs in substance, but written
  as structured, self-contained facts rather than narrative markdown
- Agent docs may intentionally omit explanatory detail that is useful to
  humans but unnecessary for an AI agent; they are a separate representation
  of the same underlying knowledge, not simply a JSON translation of the
  developer docs

## consumers/

- [getting-started.md](consumers/getting-started.md) — first application: modules, components, `IComponentConfig`, hosting and logging choices.

For developers *using* Light Frame as a library in their own applications.
Explains how to use each part of the public API, from the consumer's point
of view (not internals).

- A file structure that mirrors `src/`, matching the public projects a
  consumer would actually reference, e.g.:

```
consumers/
├── getting-started.md
├── Xpleria.LightFrame/
│   └── ...
├── Xpleria.LightFrame.Web/
│   └── ...
├── Xpleria.LightFrame.SelfHost/
│   └── ...
└── ...
```

## Conventions across folders

- `developers/` and `consumers/` both mirror the `src/` folder hierarchy,
  but from different points of view (implementation vs. usage). The same
  project may have a doc in both places, covering different things.
- `internal/` and `agents/` are flat/structured by topic rather than by
  source layout, since they don't describe code file-by-file.
- As the project evolves, keep each folder's structure in sync with `src/`
  where applicable, and update `agents/` when the underlying knowledge
  or behavior changes meaningfully.