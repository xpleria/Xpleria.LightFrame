# Review findings — tracked (external review 2026-10-09, rounds 1–2)

Items from the external review of the P2–P4 work that are verified but not part of a phase
commit, with their current position after review round 2 (2026-10-10). Each is either a design
decision awaiting approval or a deferred test-strength item.

1. **Host-shipped dependency unification — DECIDED (round 2): keep the current policy.**
   Default-context first, then the module's own folders; module-private resolution applies only to
   dependencies the host does not have. The round-2 notes confirmed this was the reviewer's
   position all along (the round-1 summary misread it). The proof now covers a REAL version skew:
   on net9+ the fixture compiles a genuinely different version of a host-shipped assembly with
   `System.Reflection.Emit.PersistedAssemblyBuilder` (the doc 8.F fixture policy) into the module
   folder and asserts the host copy still wins
   (`ModuleLoadContext_HostShippedDependency_UnifiesWithHostCopy_EvenWithVersionSkew`); the net8
   leg pins the identity shape (net8 has no persisted-emit API).
2. **Server-ordering and shutdown tests — deferred to Phase 5**, where a real server hosted
   service exists; agreed in round 2. P5 (2026-10-10) covered the pipeline gate empirically:
   owner-gate 404/sibling/restore tests, an SPA-fallback test, a live smoke serve check (SPA
   index 200; `/framework/log-hub` reachable), and a scan-determinism test. Full server
   hosted-service ordering/shutdown tests remain a P5 follow-up once a real server
   `IHostedService` consumer exists.
3. **Deferred items carried:** `configVersion` stamp (doc 3.3.0 §4), the `IApplicationContext.Root`
   throwing default (unreachable in the framework; removal is a breaking Abstractions change), and
   the S2139 owner label (corrected to the execution numbering this round; the findings themselves
   are P6's).

## Fixed in round 2 (2026-10-10)

- **net8 CI leg**: `bitbucket-pipelines.yml` now installs the .NET 8 runtime into the muxer's
  directory before testing (the `sdk:10.0` image ships only .NET 10 — the leg would otherwise
  fail, or silently run on net10 under a roll-forward), and `TestHostRuntimeTests` asserts the
  net8 leg really executes on an .NET 8 runtime (`Environment.Version.Major == 8`).
- **Migrator rename**: the legacy store is renamed `.migrated` only on a COMPLETE migration (no
  unmatched keys, no section errors). A partial migration keeps the store in place — its remaining
  entries are still read there by the legacy model (`JsonConfig` treats a missing file as an empty
  store, verified), so a rename would silently empty the settings of components not on
  `IComponentConfig` yet. Test: `Migrate_PartialMatch_KeepsStoreForTheLegacyModel`.
- **`BaseModule`2.LoadAsync` first-caller token**: the shared load task now carries the module's
  application-context lifetime token (the same contract `BaseApplication.LoadAsync` got in
  round 1); the parameter cancels only the caller's wait.
- **Spine instance isolation**:
  `StartAsync_InstanceAwareFallback_PutsFilesUnderTheInstanceConfigFolder` covers the
  instance-aware fallback — `LightFrame_Instance` + `LightFrame_ConfigFolderBasePath` without
  `config-root`, asserting the component file lands under `Config/{instance}/`.
- **Instance-name sanitization** (implemented from the round-2 proposal): the resolved instance
  name must match `[A-Za-z0-9._-]{1,64}` and not be exactly `..` (the name becomes a path segment
  in both the lock file and the config folder); violations fail fast at composition
  (`LightFramePathsTests`).
