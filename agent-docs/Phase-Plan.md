## Re-sequenced phase plan

```mermaid
flowchart TD
    P0["P0 Build + test harness<br/>(no behavior change)"]
    P1["P1 Resolution seam<br/>paths/instance/config-root via IConfiguration"]
    P2["P2 Hosting spine + load moment<br/>+ ownership model"]
    P3["P3 Module lifecycle + DI discovery"]
    P4["P4 Configuration system"]
    P5["P5 Web stack (pipeline only)"]
    P6["P6 Logging + observability"]
    P7["P7 Packaging + CI publish"]
    P0 --> P1 --> P2 --> P3 --> P4 --> P5 --> P6 --> P7
    P1 -.->|one writer| P3
    P1 -.->|one writer| P4
    P2 -.->|ILoadableElement consumed| P3
    P2 -.->|ConfigureAppInternal seam| P5
```

---

### Phase 0 — Build & test harness · *no behavior change*
**Now:** plan Phase 0 + the testing half of plan Phase 6 (xunit.v3 4.0.1, net10, coverage gate, test fixture-placement policy from8.F), + `examples/Directory.Build.props`.

**Why merged:** Phase 0 already has to write tests; writing them on xunit 2.9.3 and migrating in P6 is scheduled rework. Doing the harness now is strictly cheaper and every later phase inherits it.

**Lands as forward contract:** reproducible build, per-TFM CPM, `IAssemblySource` seam (behavior-preserving, before its tests), test harness, CI building the whole solution.

**Gate:** `/t:Rebuild` clean incl. all `examples/*`; Release warnings-as-errors for src+test only; `dotnet test` green with the two scanner tests **shown failing** against reverted logic.

**Explicitly does not:** touch any runtime behavior. `Constant` still static, `BaseApplication` ctor unchanged.

---

### Phase 1 — The resolution seam · *additive*
**This is the new phase, and it's the one that buys you the most.**

Introduce a single writer for every "where does X come from" question: `ILightFramePaths` (or the `IConfigRoot` precursor) exposing **config root, instance name, modules folder, plugins folder, dependencies folder** — sourced from `IConfiguration`, never from `Environment.GetCommandLineArgs()` or static `Constants`. Add `IApplicationContext.Root` to the abstractions *now*, while it's still additive.

**Why it must be Phase 1, not folded into hosting:** P3 (scanner), P4 (config) and P2 (single-instance lock) all need these values. Land one accessor and the other three *consume* it. Leave it and three phases each write their own — hotspot #1 and #2 above.

**Lands as forward contract:** `ILightFramePaths`, `IApplicationContext.Root`, `Constants` still works as a shim.

**Gate:** every layout/instance read goes through the seam; existing behavior byte-identical; tests cover instance-name resolution.

**Explicitly does not:** build the config package, touch the scanner, or add `IComponentConfig`. This is a seam, not a feature.

---

### Phase 2 — Hosting spine, load moment, ownership · *the structural core*
Plan Phase 1 **plus** the Phase 5.0 items that are structural: the four moments (compose → load → pipeline → start), `ILoadableElement` with default interface members, the model-(1)-vs-(2) decision, and `ApplicationHostedService` as `IHostedService`.

**Why hosting and the moment split must be one phase:** hotspot #3. `BaseApplication`'s ctor `IServiceProvider` parameter must go, and the only correct way to resolve it is a single `Build()` in one place with module load immediately after — which is precisely the load moment. Splitting these across P1 and P5 means re-editing `BaseApplication`, `BaseModule`, and `ServiceFactory` twice.

**Keep model (2) as the transitional web implementation**, behind the new `ConfigureAppInternal(WebApplication)` seam, so the pipeline rewrite in P5 is a body swap rather than a restructure. This is the key move: you decide *ownership* now (cheap, one decision) but you don't touch *mappings* yet (expensive, needs `IComponentConfig` from P4).

**Lands as forward contract:** `ILoadableElement`, `IHostedService` adapter, per-instance file lock, `ConfigureAppInternal(WebApplication)` signature, pre-`Build()` hook replacing `ConfigureHost`.

**Gate:** console + Windows service + systemd off one host path; graceful shutdown; the server-dependent-module deadlock test.

**Explicitly does not:** map endpoints, touch hubs, or re-type `WebModule`'s mapping code.

---

### Phase 3 — Module lifecycle & DI discovery
Plan Phase 2 verbatim, with one change: the scanner reads folders from **Phase 1's seam**, not `Constants`. Preserves the per-module `ServiceProvider`; Scrutor populates, doesn't replace. ALC for plugins; drop `AppDomain.AssemblyResolve`; drop the `~/.nuget/packages` probe.

**Why after P2:** modules now get constructed after `Build()`, so discovery and construction are one coherent change. Doing discovery first means the scanner's registration shape is redone when construction moves.

**Gate:** discovery finds all three element kinds, isolates one bad assembly per-type, per-module providers stay separate; the shared-assembly filter applies to the base-directory scan too.

---

### Phase 4 — Configuration system
Plan Phase 3 as written — and now it's genuinely *additive*, because `IApplicationContext.Root` and the root path already exist from Phase 1.

**Why after P3:** `BaseApplication.cs:450–548` walks `module.ElementConfig` / `plugin.ElementConfig` to register config entries, so config enumeration is a function of module load order. Config-before-DI means writing that walk twice.

**Lands as forward contract:** `Xpleria.LightFrame.Configuration`, `IComponentConfig`, per-section repair, `(RelativePath, Format)` identity, write path with `UserEditable`.

---

### Phase 5 — Web stack · *pipeline only*
Plan Phase 5, minus items 1–2 (already done in P2). What's left is genuinely mechanical: minimal-API re-typing, Newtonsoft→`System.Text.Json` SignalR, static assets, owner-metadata gating middleware.

**Why a separate phase is safe now:** because P2 fixed the seam and P4 supplied `IOptionsMonitor` + the write path, this is a body swap behind a signature that hasn't changed since P2.

**Gate:** hubs reachable, SPA fallback works, disabled plugin 404s while a sibling serves, TypeScript client still interoperates.

---

### Phase 6 — Logging & observability · *moved after web*
Plan Phase 4, deliberately relocated. **Why:** `/health` and the "hubs as monitoring surface" (§7.2.C) are served by the web layer. Doing observability before web means building the health endpoint and hub instrumentation against a pipeline that P5 then rewrites. After P5 they're written once.

**Gate:** structured logs carry `TraceId`/`SpanId`; `/health` reflects real framework state; core packages carry zero observability dependencies.

---

### Phase 7 — Packaging, versioning, publishing
Plan Phase 6 remainder: GitVersion, SourceLink/signing, `dotnet pack` (decoupled from build, per P0), publish on tag, Dependabot.

**Note:** the plan's `GeneratePackageOnBuild` → packages side effect is removed in P0, so P7 only adds versioning and publishing — nothing to untangle.

---

## The anti-overhaul rules

Five contracts, each landed by an early phase and consumed-only by later ones:

| Contract | Landed in | Consumed by |
|---|---|---|
| `ILightFramePaths` / `IApplicationContext.Root` | P1 | P2, P3, P4 |
| Single `Build()` + four moments + `ILoadableElement` | P2 | P3, P4, P5 |
| `ConfigureAppInternal(WebApplication)` signature | P2 | P5 |
| `IAssemblySource` seam | P0 | P3 |
| Test harness + fixture policy | P0 | every phase |

**Architecture rules and owner-approved guardrails:**

1. **Exactly one writer per fact.** Config root, instance name, and folder layout each get one accessor in P1. If P3 or P4 introduces a second source of truth, that's the signal you've started to duplicate — the plan's own §3.2.9 "one-writer" rule applied to layout rather than config.
2. **A phase that must edit a prior phase's *contract* has failed its gate.** Behavior changes behind a stable signature are fine; signature changes mean the earlier phase was landed wrong. Build that into review: the diff for each phase should show additions and body changes, not contract edits.
3. **Make unsupported behavior explicit.** If a feature appears in the public API, callers must be able to tell whether it is supported, optional, or reserved. Do not silently ignore an option or return an incomplete result when it cannot be honored.
4. **Keep extension points proportional to demonstrated variation.** Add interfaces where independent implementations, ownership boundaries, or testability justify them; do not add provider abstractions only because another implementation might exist someday. These are constraints, not new features. Owner record: `Owner-Decisions-2026-10-19.md`; final rulings: `Owner-Decisions-Resolution-2026-10-19.md`.

**`net8.0` support policy (owner decision, 2026-10-19):** retain `net8.0;net10.0` for now and
reassess before the first stable release and periodically thereafter. .NET 8 reaches end of support
on November 10, 2026; that is a review and documentation milestone, not an automatic removal date.
Continue validating both library/test targets in CI. Examples remain on their explicitly configured
`net8.0` target under the existing examples policy and are compiled by the whole-solution CI; keep
that compatibility sample and the documentation aligned. After the cutoff, document that .NET 8
receives no Microsoft security updates. Remove the TFM only
if maintenance cost, dependency support, or consumer benefit justifies it. This supersedes the
previous recommendation to schedule removal immediately after EOL. See
`Owner-Decisions-2026-10-19.md`.
