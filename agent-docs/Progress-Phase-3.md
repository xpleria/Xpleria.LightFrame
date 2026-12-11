# Progress — Phase 3: Module lifecycle & DI discovery

> Status: **P3 complete and gated. P4 (configuration system) complete — see Progress-Phase-4.md.**
>
> **Correction (recorded in P4):** the P3 commit shipped two defects the P3 gate could not catch —
> the `DefaultAssemblySource` base-directory comparison never matched (a trailing-separator
> mismatch sent every base-directory dll into a collectible context; runtime breakage on net8) and
> Scrutor 7.0.0's nuspec floors M.E.DI.Abstractions/DependencyModel at 10.0.0 (poisons net8
> graphs). Both fixed in the P4 commit; details in Progress-Phase-4.md §Defects.

Source plan: `agent-docs/Phase-Plan.md` §Phase 3, `docs/upgrade/02-Dependency-Injection.md`
(§2.1.1 scanner bugs — landed in P0; §2.2.A–E target state; §2.3 migration steps; §2.4 checklist),
`docs/upgrade/01-Core-Abstractions.md` §1.2.3 (`ElementConfig` family classification).

## What lands (forward contracts per the anti-overhaul table)

| Contract | Where |
|---|---|
| Scanner reads folders from the P1 seam (`ILightFramePaths`) | landed in P1/P2; P3 keeps it |
| One load per assembly per scan (was one load per element kind) | core `DefaultConfiguration.ScanFolder` |
| `ReflectionTypeLoadException` isolated per type; broken assemblies skipped with a warning, not silently | core `DefaultConfiguration.ScanFolder` (Scrutor's `GetLoadableTypes`) |
| Scrutor 7.0.0 populates registrations (`AssignableTo(serviceType)`, `publicOnly: false`, `As(serviceType)`, singleton) | core; per-module provider unchanged |
| Shared-assembly deferral: contract assemblies never re-loaded; `System.*`/`Microsoft.*` framework assemblies deferred in the base-directory scan | core `Reflection/ContractAssemblies.cs` |
| Collectible folder-scoped `ModuleLoadContext` for modules/plugins (per-directory, one context per module/plugin folder) | core `Reflection/ModuleLoadContext.cs` |
| `DefaultAssemblySource`: base directory → default context (unchanged), `Modules/` → scoped context | core `Reflection/DefaultAssemblySource.cs` |
| Global `AppDomain.AssemblyResolve` hooks removed (ServiceFactory, Topshelf ServiceFactory, CloudService); `AssemblyResolver` deleted incl. the DEBUG `~/.nuget/packages` probe | core / Topshelf / Cloud |
| `ConfigureApplication<TApplication>()` on `ServiceCollectionExtensions`; `DefaultConfiguration.AddApplication` an `[Obsolete]` shim | core |

## Decisions (implementation-level, within the plan's authority)

1. **Registration order preserved.** The folder walk and the element-kind order per folder are
   byte-for-byte the old ones (base: IModule→IPlugin→IComponent; Modules root & per-module:
   IModule→IComponent; Plugins root & per-plugin: IPlugin), so `GetServices<...>` order and
   `ScannedPluginsList`/`ScannedComponentsList` order behave as before. What changed is only that
   each dll in a folder is now loaded once and registered for all its kinds, instead of reloaded
   once per kind.
2. **Per-type isolation comes from Scrutor's `GetLoadableTypes`** — it implements exactly the
   spec's `SafeTypes`: `assembly.GetTypes()` inside try/catch, `ReflectionTypeLoadException` →
   `ex.Types.Where(t => t is not null)`, other exceptions → empty. The scanner keeps the real
   runtime assignability check (`AssignableTo(serviceType)` → `otherType.IsAssignableFrom(type)`,
   verified in Scrutor 7.0.0 source) and adds `publicOnly: false` so non-public element classes
   keep registering (Scrutor's default is public-only; the old scanner registered them).
3. **Contract-assembly deferral is exact-name, the prefix rule is scan-local.** `ContractAssemblies`
   unifies the spec §2.2.C set (host, `Xpleria.LightFrame.Abstractions`, the M.E. *abstraction*
   packages + `Microsoft.Extensions.Primitives`) everywhere it matters: the scanner never loads
   or reflects over them, and `ModuleLoadContext.Load` returns `null` for them so the default
   context supplies the host's copy. The `System.*`/`Microsoft.*` prefix rule applies only to the
   base-directory scan, per §2.1.1 #4 — a plugin may still ship its own non-contract
   `Microsoft.*`/`System.*` package version.
4. **`ModuleLoadContext` resolution order** (per §2.2.C with the plan's three constraints):
   contract names → `null` (host's copy); then any process-loaded assembly by simple name (same
   identity heuristic the old global resolver used); then `Default.LoadFromAssemblyName`; then
   the module's own folder, then its `Dependencies` folder. It is collectible but nothing calls
   `Unload()` yet — runtime plugin reload is not a requirement this phase; the contexts behave as
   ordinary load contexts until then.
5. **No `AssemblyDependencyResolver`** — it needs a `.deps.json` next to the entry assembly,
   which the flat `Modules/{module}/Dependencies` layout does not have (§2.2.C constraint 3).
   The probing is explicit over the module folder and its `Dependencies` folder instead.
6. **`MetadataLoadContext` stays dropped** (§2.2.A) — Scrutor's `GetLoadableTypes` gives the
   per-type isolation on the real load, one pass, no reference-set problem.
7. **`ConfigureApplication` returns `IServiceCollection`** (fluent); the old `AddApplication`
   shim forwards. Per the P1/P2 pattern the shim is removed at a later phase.

## Gate (verified from a clean tree, after the items above were implemented)

| Check | Result |
|---|---|
| `dotnet build -c Release -t:Rebuild` (whole solution incl. examples) | **0 errors, 38 warnings** — see baseline below |
| `dotnet test -c Release` | **30/30 passed** (18 from P0–P2 + 5 new scanner tests + 1 per-module-provider isolation + 6 load-context tests) |

**Warning baseline after P3** (Release Rebuild; counts are findings per TFM):

| Diagnostic | Count (per TFM) | Owner |
|---|---|---|
| S2139 | 16 | Phase 6 (logging/observability — execution numbering; the plan's Phase 4) — 2 fewer than P2: the deleted `AssemblyResolver` rethrow |
| S6444 | 6 | Phase 3 (input handling) — unchanged |
| MA0009 | 6 | Phase 4 (configuration/input handling) — unchanged |
| S4036 | 4 | Phase 5 (web/process launching) — unchanged |
| S1133 | 6 (3 sites: two `[Obsolete]` Topshelf `ServiceFactory` classes; `DefaultConfiguration.AddApplication` shim) | deliberate deprecations |

Net vs the P2 baseline (38): S2139 −2 (AssemblyResolver deleted), S1133 +2 (AddApplication shim).
Total unchanged at 38 per TFM.

## What landed

- `DefaultConfiguration.AddModulesAndPlugins` rewritten around `ScanFolder`: one
  `assemblySource.LoadFrom` per dll, Scrutor `services.Scan(...)` per element kind for
  registration, warning-logged skip for broken assemblies, contract/framework deferral filter
  (exact contract names everywhere; `System.*`/`Microsoft.*` prefix in the base-directory scan).
- `Reflection/ContractAssemblies.cs` — the unified-contract name set and the
  `ShouldSkip(path, deferFrameworkAssemblies)` classifier (metadata-only read via
  `AssemblyName.GetAssemblyName`; unreadable files are not skipped, so the loader still reports
  them).
- `Reflection/ModuleLoadContext.cs` — collectible, folder-scoped `AssemblyLoadContext` with the
  resolution order above. One context per module/plugin *directory* (a module's assemblies share
  one context, so their references to each other resolve inside it).
- `Reflection/DefaultAssemblySource.cs` — base-directory loads into the default context
  (unchanged behaviour); `Modules/` loads into the cached per-directory `ModuleLoadContext`.
- `AppDomain.AssemblyResolve` hooks removed from `ServiceFactory.RunAsync`,
  `Topshelf/ServiceFactory.Run`, `CloudService.RunAsync`; `AssemblyResolver.cs` deleted
  (its only consumers were the hooks) — the DEBUG `~/.nuget/packages` probe goes with it.
  `GenericService.ConfigureBaseServices` no longer sets `AssemblyResolver.Paths`.
- `DependencyInjection/ServiceCollectionExtensions.cs` — `ConfigureApplication<TApplication>()`;
  `DefaultConfiguration.AddApplication` forwards (obsolete).
- Per-module DI isolation untouched: `BaseModule<TComponent,TPlugin>.OnStartHostAsync` still
  builds the module's own `ServiceProvider`; Scrutor never sees that collection (the module's
  components/plugins populate it through their `ConfigureServices`).

## Tests (what the gate exercises)

- `ModuleScannerTests` — the two P0 regression tests still pass on the new scanner; new:
  load-once per assembly (`AttemptCountFor == 1`), non-public element types register, per-type
  `ReflectionTypeLoadException` isolation (loadable types register, failure does not escape),
  broken assembly skipped visibly while a sibling still registers, and the base-directory scan
  defers every `System.*`/`Microsoft.*`/contract assembly in the real test bin.
- `ModuleProviderTests` — two modules registering different implementations of one interface
  resolve their own implementation from their own provider; neither sees the other's.
- `AssemblyLoadContextTests` — base-directory load stays in the default context (same instance);
  a module-folder copy of the test assembly loads through the scoped context at its own path and
  its `IModule` implementers are assignable to the host contract (unification, end to end); the
  context is reused per directory; contract names resolve to `null` (host's copy); the
  `Dependencies` probe verifies file identity and loads into the module context; a missing
  dependency resolves to `null` instead of throwing.

## Not exercised here (recorded honestly)

- **The full `ModuleLoadContext.Load` chain through a `Dependencies` folder cannot be driven
  end-to-end in tests**: any real assembly available to the test process is already loaded or
  default-context-loadable, so steps 2–3 legitimately win. The probe step is exercised directly;
  the chain around it is pinned by the contract-deferral and missing-dependency tests.
- **Runtime plugin `Unload()`** — not a requirement this phase; contexts are collectible but
  nothing holds lifetime control yet (§2.2 scope note).
- **The `Dependencies`-folder scoping is a behaviour delta**: the old global resolver found
  dependencies anywhere on the machine (recursive scan, `~/.nuget/packages` in DEBUG); a module's
  dependencies must now live in its own `Dependencies` folder — which is what the layout docs
  always specified. A plugin depending on a dependency only present in its *parent module's*
  `Dependencies` folder no longer resolves it.
- Runtime Windows-service/systemd installs (P2 note) remain unexercised on this machine.

## Checklist items satisfied elsewhere

- §2.4 "ElementConfig family classified" — the shim/break table exists at
  `docs/upgrade/01-Core-Abstractions.md` §1.2.3 (`IElementConfig`/`ComponentConfig<,>` broken
  deliberately in P4; `IElement.ElementConfig` dropped in the target, no shim). P4 implements it.
- §2.4 "Container ownership for the web layer decided and documented" — decided in P2
  (`Progress-Phase-2.md`): controllers/hubs resolve from the host container under model (1) in
  P5; module-scoped services are invisible to them; the publish step is
  **delegating factories, never re-registrations**
  (`services.AddSingleton<T>(sp => moduleProvider.GetRequiredService<T>())`).

## Where P4 starts

P4 (Configuration system) consumes the load order this phase locked in:
`BaseApplication` walks `module.ElementConfig` / `plugin.ElementConfig` to register config
entries as a function of module load order, so config enumeration follows the P2/P3 discovery
shape. Lands as forward contracts: `Xpleria.LightFrame.Configuration`, `IComponentConfig`,
per-section repair, `(RelativePath, Format)` identity, write path with `UserEditable`.

## Modernization point 2 follow-up — A-002 discovery (2026-10-27)

The initial audit found that an absent `ModulesFolderPath` returned before scanning a separately configured `PluginsFolderPath`. The scan now treats the two configured roots independently and returns only before nested per-module enumeration. The red-first regression `AddModulesAndPlugins_MissingModulesFolder_StillScansIndependentPluginFolder` initially hit fixture compile errors while the optional plugin-root helper/XML docs were being added; after that test-fixture correction, it failed because the DLL was not attempted, then passed after the production fix on net8.0 and net10.0. Release/Debug whole-solution rebuilds passed with 0 errors and 8 existing S1133 warning instances; full MTP suites passed 283/283 per configuration. Point 2 was authorized at this snapshot; its changes were subsequently committed locally as `982e473` (not pushed). The 2026-10-28 independent audit found no blockers.

## Modernization point 3 follow-up — end-to-end ALC dependency load (2026-10-28)

The earlier “full `ModuleLoadContext.Load` chain … cannot be driven end-to-end” limitation describes the original P3 checkpoint and is superseded for dependency probing by `ModuleLoadContext_LoadFromEntryAssembly_ResolvesDependencyThroughLoadChain`. The test uses separately compiled entry/dependency fixture assemblies, loads the entry through `DefaultAssemblySource.Instance.LoadFrom`, invokes a method to force the CLR dependency request, and asserts the dependency's path and shared non-default load context. Temporarily disabling dependency-folder probing made the regression fail; the restored production resolver passed. The fixture projects are copied to each test TFM's output. Full point-3 Release/Debug MTP suites passed 299 total, 0 failed/skipped; point-2 changes were subsequently committed locally as `982e473` (not pushed). Runtime unload remains out of scope.
