# Progress — Phase 4: Configuration system

> Status: **P4's original gate and the external review round (2026-10-09) remain complete. The 2026-10-27 modernization audit found and fixed A-009's explicit-null section handling; current regression evidence is recorded at the end of this file. P5 not started.**

Source plan: `agent-docs/Phase-Plan.md` §Phase 4 ("genuinely additive"), `docs/upgrade/03-Configuration-System.md`
(§3.2 target state, §3.2.4 load→bind, §3.2.7 write path, §3.2.8 shared paths, §3.2.9 the bridge,
§3.3.0 migration), `docs/upgrade/01-Core-Abstractions.md` §1.2.3 (`ElementConfig` classification).

## What lands (forward contracts per the phase-plan line)

| Contract | Where |
|---|---|
| New `Xpleria.LightFrame.Configuration` package (net8.0;net10.0) — additive, no framework rewrite | new src project |
| `IConfigRoot`/`ConfigRoot` (host-owned root; `RootPath`) | `Configuration/IConfigRoot.cs`, `ConfigRoot.cs` |
| `IComponentConfig` + `IComponentConfig<TSettings>` + `ComponentConfig<TSettings>` base | `Configuration/IComponentConfig*.cs` |
| Per-section repair: Absent ≠ corrupt; Unbindable quarantined + repaired; whole-file quarantine only when the document is unparseable | `Configuration/ConfigLifecycleManager.cs` |
| `(RelativePath, Format)` file identity — same path in different formats are different files; conflicting `(path, format, section)` fails fast | `Configuration/ComponentConfigBinder.cs` |
| Write path with `UserEditable`: partial update (objects merge, arrays replace whole, null = no-op, `{}` = no-op), validate-against-`SettingsType`-before-write, per-path write lock, atomic write (temp + move) | `ConfigLifecycleManager` |
| Legacy store migrator (3.3.0): full-name matching ignoring case/version, defaults under migrated values, unmatched keys reported, `.migrated` rename, idempotent re-run | `Configuration/LegacyConfigMigrator.cs` |

## The bridge (3.2.9(a) — component config is declared at host level)

- The assembly scan now registers `IComponentConfig` implementations in **every** folder it
  scans, as **instances** (`Activator.CreateInstance` at scan time) so descriptors carry
  `ImplementationInstance`. A config type without a parameterless constructor is skipped with a
  warning (stateless-metadata rule).
- The compose pass (`ComponentConfigBinder.ConfigureComponentConfigs`) runs in
  `GenericService.InitApplicationAsync` **after** consumer registrations and **before** the single
  `Build()`: enumerates descriptors (never resolving a provider), fails fast on factory-registered
  configs and on `(RelativePath, Format, SectionName)` conflicts, groups by `(RelativePath, Format)`,
  runs the lifecycle pass once per group, adds the file to the host `IConfiguration`
  (`AddJsonFile`, `optional: false`, `reloadOnChange: owners.Any(ReloadOnChange)`), binds each
  settings type via the real `Configure(IServiceCollection, IConfiguration)` overload (reflection —
  the scan is not AOT-safe either), and publishes `IConfigRoot` + `ConfigLifecycleManager`
  singletons. With no configs registered the whole pass is a no-op — store-based consumers are
  untouched.
- Root resolution: `configuration["config-root"]` — command line (`--config-root=x`, via the raw
  command-line provider), environment (`LightFrame_config-root`), appsettings, or the framework
  fallback (the legacy `ConfigFolderPath`) passed by the spine.

## Decisions (implementation-level, within the plan's authority)

1. **`AddComponentConfig<TSettings>` registers metadata only** — the doc's helper also wired
   `BindConfiguration`; here the binding happens once, in the compose pass, so scanned and
   manually registered configs bind identically and nothing double-binds.
2. **`UpdateUserSection` enforces `UserEditable` at the framework level**, not only in the hub:
   the write path is a privilege (3.2.7 #4); the manager rejects non-user-editable owners with a
   structured error before reading anything. The internal `UpdateSection` (no gate) is for the
   framework's own migration only.
3. **Files are written camelCase** (matching the legacy `JsonSettings` convention and the TS
   client's wire format); binding is case-insensitive, so legacy values merged over defaults bind.
4. **`ValidateDataAnnotations().ValidateOnStart()` not wired** — the reflection binding path
   cannot add typed validators; recorded as deferred, not skipped silently.
5. **YAML remains unsupported.** Owner ruling (2026-10-19): remove `ConfigFileFormat.Yaml` for now. Keep `ConfigFileFormat` as the public extension point, document additional formats as future capability rather than available support, and revisit the extension contract before 1.0. The YAML package remains deferred until a real consumer validates the complete lifecycle. Implemented: the source removal leaves only JSON, and tests verify the enum surface and fail-fast unknown-format behavior. See `Owner-Decisions-Resolution-2026-10-19.md`.
6. **Cross-process write lock deliberately not implemented** — in-process per-path
   `SemaphoreSlim` only; a second process on the same root is not a supported config-write
   deployment (3.2.7 wording followed; recorded).
7. **Legacy-key matching**: exact assembly-qualified key wins. If absent, match the key's
   type-name part (before the first comma) to the settings type's full name case-insensitively;
   load a single match, but if multiple keys match, throw `InvalidOperationException` with the
   sorted candidates. The assembly-identity tail is ignored for this fallback; renamed types
   still do not match and are reported, per 3.3.0 #2.
8. **Store rename policy**: renamed to `{path}.migrated` only when at least one entry migrated;
   zero-match and unreadable stores stay in place and are reported — a rollback artifact is never
   consumed for nothing.
9. **The legacy store model, `Constants`, `Mono.Options` flags and the `ElementConfig` family
   are untouched** — the store keeps working alongside (checklist: "existing store-based
   consumers still build"); the `ElementConfig` family classification is already documented in
   `01-Core-Abstractions.md` §1.2.3 and its breaking edits land with the phase that removes the
   old model.
10. **Schema discovery will preserve hand-authored JSON Schemas.** Owner ruling (2026-10-19): expose schemas through optional component-configuration metadata; a missing schema is omitted from discovery, while a supplied invalid schema fails fast with component/resource context. Automatic generation and elaborate provider abstractions are deferred. Implemented by optional `IComponentConfig.SchemaResourceName` metadata, `ComponentConfigSchemaCatalog`, and the SignalR schema-list merge; tests cover omitted resources and invalid content. See `Owner-Decisions-Resolution-2026-10-19.md`.

## Gate (verified from a clean tree)

| Check | Result |
|---|---|
| `dotnet build -c Release -t:Rebuild` (whole solution incl. examples) | **0 errors; warning counts identical to P3** (S2139 32, S6444 12, S1133 12, MA0009 12, S4036 8 — i.e. 38/TFM; the new package adds zero findings, Release enforces warnings-as-errors on src/). Superseded by the review round below: the regex fixes clear S6444/MA0009 entirely — the gate is now **26 warnings/TFM** (S2139 16, S1133 6, S4036 4) |
| `dotnet test -c Release` | **60/60 passed** (30 prior + 30 new: 8 lifecycle, 8 write-path, 7 compose-bridge, 6 migrator, 1 scanner-registration) |
| Example-app smoke run (net8, the full spine: compose → config → scan → module init → web host start) | **Application started, no failures** (previously crashed; see the defects below) |

## Review round (external review of the P2–P4 work, 2026-10-09)

Verified all claims; resolutions per item. Fixed in this round:
- **Config bridge read the wrong configuration** (review #1, confirmed): the binder's
  `fallbackRootPath` came from `LightFramePaths(builder.Configuration)` — the host builder's
  chain, which has no command-line provider — so `--instance`/`--config-root` never reached the
  component-config pass, and paths had two sources of truth. Fixed: `InitApplicationAsync` builds
  `DefaultConfiguration.BuildConfiguration()` once, chains it into the host builder
  (`AddConfiguration`), and paths/compose/binder all read that one chain.
  Spine-level regression test added (`GenericServiceSpineTests`): through
  `GenericService.StartAsync`, the component file lands in the root given via
  `LightFrame_config-root` (env; the command line drives the same chain).
- **`ModuleLoadContext` step 2 broke isolation** (review #2, confirmed): it returned any
  process-loaded assembly by simple name, whatever context — another module's private copy could
  satisfy this module's bind. Fixed: step 2 now considers only default-context assemblies.
  Tests: a foreign collectible copy is not handed out (the host copy is); a module-folder copy of
  a host-shipped dependency still unifies with the host (policy pinned — see the tracked list).
- **Tests only ran on net10** (review #3, confirmed): `test/Directory.Build.props` now
  multi-targets net8.0;net10.0 — the net8 leg is the compat-TFM safety net that would have caught
  both P3 regressions. 128 tests, both TFMs.
- **Migrator was never called outside tests** (review #5, confirmed): the compose pass now runs
  the one-time legacy migration over `dev-config.json`/`user-settings.json` in the legacy config
  folder (the fallback root) before the lifecycle pass; outcome (migrated entries, unmatched
  keys, section errors, unreadable store) is logged through the framework binder logger.
- **Regex findings** (review #6): `UrlStringExtension.ToUrlFriendly`'s three regexes got the
  shared one-second timeout — S6444×12 and MA0009×12 cleared; the gate is now 26 warnings/TFM
  (S2139 16, S1133 6, S4036 4).
- **First caller's cancellation token was captured by the shared load** (review #6, confirmed):
  `LoadAsync`'s single-flight task now carries the application's lifetime token; the caller
  parameter cancels only the caller's wait.
- **`Console.ReadKey()` in the three startup-failure paths** (review #4, partially): all three
  sites are now interactive-only and best-effort (`Environment.UserInteractive`, redirected
  streams, `InvalidOperationException` tolerated) — they can no longer hang a service/container
  run or replace the exception being reported.
- **Conflict diagnostics**: `FailFastOnConflicts` now names the config types, not just the
  settings types (the old message made two different configs with one settings type look like a
  duplicate registration).
- **Test fixtures made spine-safe**: the whole test assembly is scanned by any spine test, so
  deliberately-broken fixtures may not exist as scanned types — the unknown-format fixture became
  a runtime `DispatchProxy` shape, and the conflicting-section fixture got a unique identity (its
  test constructs the conflict locally).

Tracked (not fixed here) — `agent-docs/Review-Findings-2026-10-09.md`.

**Round 2 (2026-10-10)** applied as well: the net8 CI leg (runtime install in
`bitbucket-pipelines.yml` + the `TestHostRuntimeTests` roll-forward guard), the migrator renames
the store only on a COMPLETE migration (partial migrations keep it for the legacy model), the
same first-caller-token fix in `BaseModule`2.LoadAsync`, a spine instance-isolation test
(instance-aware fallback → `Config/{instance}/`), and instance-name validation
(`[A-Za-z0-9._-]{1,64}`, not `..`, fail-fast). The host-shipped unification policy is DECIDED
(kept) and now proven against a real version skew on net9+ (`PersistedAssemblyBuilder` fixture);
server-ordering/shutdown tests deferred to P5. 155/155 tests across both TFMs; gate unchanged
(0 errors, 26 warnings/TFM); smoke run clean.

## Defects found and fixed in this phase (P3 regressions, both from P3's commit `a3082ef`)

1. **`DefaultAssemblySource.LoadFrom` base-directory comparison never matched**
   (`Reflection/DefaultAssemblySource.cs`). `AppContext.BaseDirectory` ends with a directory
   separator; `Path.GetDirectoryName(...)` does not — the ordinal comparison failed for every
   assembly, so **every base-directory dll loaded into a collectible `ModuleLoadContext`** instead
   of the default context. Non-contract framework assemblies (Web, Web.Abstractions, SelfHost, …)
   then existed twice — once in the default context, once collectible — and the JIT's
   cross-context signature match failed with a bogus `MissingMethodException: 'Void
   WebModule`2.ConfigureSettings(IWebSettings)'` on the example app's first module base call.
   Found by bisecting the phases with smoke runs (master, P1, P2 run; P3 crashes) and by an
   assembly-load probe; no assembly bind ever failed, which ruled out the assembly-resolution
   paths and pointed at type-identity. **Fix**: compare
   `Path.TrimEndingDirectorySeparator` on both sides. The P3 base-directory test could not catch
   this — both paths return an instance at the same `Location` — it now asserts `Assert.Same`
   against the running assembly.
2. **Scrutor 7.0.0 floors `Microsoft.Extensions.DependencyInjection.Abstractions` and
   `Microsoft.Extensions.DependencyModel` at 10.0.0 in its nuspec for every TFM**, poisoning every
   net8 consumer (one 10.0.0.0 assembly next to the 8.0.30 shared frameworks). **Fix**: Scrutor
   pinned to **6.1.0**, verified to carry the exact semantics the scanner relies on
   (`GetLoadableTypes` per-type isolation, `AddClasses(publicOnly:)`,
   `IsBasedOn` → `IsAssignableFrom`) and to floor at 8.0.1/8.0.2. The interim unification of the
   net8 pins on 10.0.0 was reverted.

## Tests (what the gate exercises)

- `ConfigLifecycleManagerTests` — missing file → defaults; absent section → defaults, no
  quarantine, other sections preserved; explicit-null section → unbindable, `.bad.json` retains the
  original and defaults repair only that section; valid section → byte-for-byte untouched; unbindable
  section → `.bad.json` with the original, section repaired, siblings survive; unparseable file →
  whole-file quarantine + regeneration; shared file → one file, two sections; unknown enum values → fail-fast;
  internal `InspectSection` classification.
- `ConfigUpdateTests` — recursive merge, whole-array replace, null-property no-op, empty-payload
  no-op, type-mismatch rejects the whole update (file untouched), non-user-editable rejected,
  malformed payload → structured error, concurrent updates to different keys all persisted (the
  per-path lock serializes).
- `ComponentConfigBindingTests` — options bound from the file, root registered, existing file
  values bind (not defaults), `IOptionsMonitor` tracks a file change under `ReloadOnChange`,
  factory registration fails fast, conflicting section fails fast, no-configs no-op, fallback
  root honored.
- `LegacyConfigMigratorTests` — fixture built from the real legacy shape (the examples' checked-in
  stores are all empty `{ "list": {} }` and cover nothing, per 3.3.0 #5): matched key merged over
  defaults (version tail and lower-cased first char ignored), unmatched key reported, unbindable
  value reported and store kept, re-run no-op, missing store no-op, unreadable store kept and
  reported.
- `ModuleScannerTests` — the scan registers a probe component config as an instance, and no
  `IComponentConfig` descriptor lacks `ImplementationInstance`.

## Not exercised here (recorded honestly)

- **Configuration migrations:** owner ruling (2026-10-19) assigns future component-schema migrations to each component; LightFrame owns loading/binding/repair and the one-time legacy-store migration only. No version metadata or migration engine until an actual settings-shape change establishes the semantics.
- **No cross-process lock or `ValidateOnStart`**; these remain deliberate deferrals.
- **Schema metadata is implemented**: optional `IComponentConfig.SchemaResourceName` points to a manifest resource in the config implementation assembly. Unavailable optional resources are omitted; invalid JSON Schemas fail under the selected dialect with component/resource context. `SettingsHub.GetSchemaList()` exposes only `UserEditable` component schemas, keyed by settings type full name, alongside the legacy list. Automatic generation remains deferred.
- **`Mono.Options` flags not migrated to System.CommandLine** (3.3.1 step 5 offers "or
  IConfiguration command-line provider" — the raw provider already carries `--config-root`; the
  `--instance/--constants` flag rebuild is deferred to the CLI/pipeline work).
- Runtime Windows-service/systemd installs (P2 note) remain unexercised on this machine.

## Owner decision follow-up — 2026-10-19 resolutions

The owner settled all three follow-up choices (see `Owner-Decisions-Resolution-2026-10-19.md`):

- Owner decision implemented: removed the unimplemented YAML enum member; retain the enum as a documented future extension point and review the format contract before 1.0. YAML itself remains unsupported; tests pin the enum surface and unknown-format failure.
- Components own future migrations of their own settings. LightFrame keeps loading/binding/repair and the one-time legacy-store migration, but adds no version metadata until an actual configuration-shape change requires it.
- Hand-authored schema discovery is implemented. Missing optional schemas are omitted; invalid supplied schema documents fail fast with component/resource context. Automatic generation remains deferred.


## Where P5 starts

P5 (Web stack · pipeline only) can consume: `IComponentConfig.UserEditable` (the settings hub's
whitelist), the write path (`UpdateUserSection` → file watcher → `IOptionsMonitor` push — the
`Task.Run` fan-out replacement), and the host `IConfiguration` now carrying component files.

## Modernization-audit remediation follow-up — A-009 (2026-10-27)

`ConfigLifecycleManager.InspectSection` now distinguishes an absent JSON property from a present explicit `null` via `JsonObject.TryGetPropertyValue`. Missing remains `Absent`; explicit null is `Unbindable`, so the existing per-section repair path preserves the original file in `.bad.json`, restores the owner's defaults, and retains sibling sections. `ConfigLifecycleManagerTests.EnsureValidConfigFile_ExplicitNullSection_QuarantinedAndRepaired` failed before the fix because no recovery copy was created and passes afterward; its assertions cover the exact original JSON backup, repaired defaults, and preserved sibling data.

Debug and Release whole-solution rebuilds passed with 0 errors and 8 existing S1133 warning instances; the full checked-in MTP suite passed 273/273 in both configurations across net8.0/net10.0 at this A-009 remediation snapshot. The original P4 implementation gate remains complete; this is a verified audit remediation, not a new configuration-format contract. See `agent-docs/modernization-audit/README.md` and `snapshots.md` for the ordered follow-up and full evidence.

## Later verification after A-008 early-stop follow-up (2026-10-27)

The A-008 follow-up expanded `ServiceFactory.RunAsync` to race startup and initialization against the stop notification. Debug and Release whole-solution rebuilds subsequently passed with 0 errors and 8 existing S1133 warning instances; the full checked-in MTP suite passed 277/277 in both configurations across net8.0/net10.0. No configuration-format behavior changed. See `agent-docs/modernization-audit/snapshots.md` Snapshot 4 for the current regression evidence and re-audit status.

## Audit-round-2 documentation follow-up (2026-10-27)

The second independent review identified an A-008 test-role attribution ambiguity in the README; it is corrected, and the original lost-event test now explicitly signals stop after creating its completed initialization task. That test failed against HEAD `148d794` with the expected timeout. No configuration-format implementation changed. The round-2 Release/Debug rebuilds succeeded with 0 errors and 8 existing S1133 warning instances; both full test runs passed 277/277. Final independent re-audit pending at that snapshot.

## Later A-008 lifecycle follow-up (2026-10-27)

The third independent audit found `Stopped` could precede host/application shutdown completion. The fourth found pending operations could continue after runner return and disposal. The latest remediation makes `Stopped` post-shutdown, cancels a run-scoped token, and retains service/lock ownership in deferred cleanup until any pending operation settles; no configuration-format behavior changed. The pending-start test verifies the actual same-instance lock excludes a second run while startup is outstanding. Focused tests passed 4/4. After deferred ownership was added, Release/Debug rebuilds passed with 0 errors and 8 existing S1133 warnings; full MTP suites passed 279/279 each (net8.0 140; net10.0 139), 0 failed/skipped. Round 5 final independent audit found no blocker; its non-blocking cancellation-callback delay suggestion is recorded in the audit follow-up.

## Modernization point 3 follow-up — shared-file multi-owner repair (2026-10-28)

`EnsureValidConfigFile_MultipleUnbindableOwners_QuarantinesAndRepairsBoth` adds the missing shared-file case: two owners have unbindable sections, the exact original JSON is preserved in `.bad.json`, both owners receive defaults, and unrelated sibling data survives. This is regression coverage only; no configuration-format behavior or owner contract changed. It passes in the full Release and Debug MTP runs (299 total per configuration, 0 failed/skipped across net8.0/net10.0). The separate A-009 explicit-null repair remains as previously recorded.
