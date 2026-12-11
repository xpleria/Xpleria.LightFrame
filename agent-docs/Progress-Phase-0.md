# Phase progress

Log of what has actually landed, with the verification evidence. The plan lives in
[Phase-Plan.md](Phase-Plan.md); the detailed spec it defers to is `docs/upgrade/00–10`. The
project's own progress log is `docs/internal/journal.md` — this file is the phase-level view.

Status: **P0 complete and gated. P1 complete and gated. P2 not started.**

---

## P0 — Build & test harness · ✅ complete

**Constraint honoured: no runtime behaviour changed.** The only production-code change in the whole
phase is the additive `IAssemblySource` seam. `Constants` is still a `static class` and
`BaseApplication`'s ctor is untouched — both verified by grep at the end of the phase.

### Commits

| Commit | Contents |
|---|---|
| `bab74c6` | Item 0a — `IAssemblySource` seam (behaviour-preserving) |
| `89cd860` | Item 0b/0c — scanner regression tests, shown failing against reverted logic |
| `b05332a` | Items 1–5 — CPM, TFMs, analyzers, test harness, shim removal |
| `75dd25e` | Item 6 — CI pipeline replacement |

### Gate (verified from a fully clean tree — all `obj`/`bin` removed)

| Check | Result |
|---|---|
| `dotnet build -c Release -t:Rebuild` (whole solution, examples included) | **0 errors, 0 warnings** |
| All 6 `examples/*` projects compile | ✅ (verified by their `bin/Release/net8.0` output) |
| `dotnet test -c Release` | **8/8 passed** (baseline was 3) |
| `dotnet test --coverage` | ✅ produces a `.coverage` report |
| `dotnet pack` | exactly the 9 shipping packages + a `.snupkg` each |
| Plain `dotnet build` creates no packages | ✅ `outputs/packages` stays empty |

### Item 0 — the scanner regression tests

The two `DefaultConfiguration` fixes were already in the repo with no test protecting them: the only
test file was `ConstantsTests.cs` (3 tests), so reverting either fix was silent.

Ordering was forced, as the plan predicted: the tests need an observable seam, and the pre-fix code
has none. So the seam landed first, behaviour-preserving.

**The tests assert on the set of paths the scan offers to `IAssemblySource`**, not on registrations.
That is what both bugs are actually about (which folders get walked), it is immune to assembly
identity caching, and it needs no fixture assemblies. Probe `IModule`/`IComponent`/`IPlugin` types
live in the test assembly; the fake source serves them only for paths under the temp root, so any
registration can only have come from the tree under test.

**Demonstrated failing** against reverted logic — each bug has its own test:

| Test | Bug it pins |
|---|---|
| `AddModulesAndPlugins_DoesNotScanDependenciesFolder` | Bug 1: the leaf-name comparison (also proves case-insensitivity via a lower-cased `dependencies` folder) |
| `AddModulesAndPlugins_MissingPluginsFolder_StillScansModuleFolders` | Bug 2: the early `return` when `Modules/Plugins` is absent |
| `AddModulesAndPlugins_StillScansNonDependenciesSiblingFolder` | anti-tautology for bug 1 — the fix must not skip *every* module subfolder |
| `AddModulesAndPlugins_RegistersTypesFromScannedFolder` | anti-tautology overall — an attempted path yields a real registration, so a scanner registering nothing cannot pass |
| `AddModulesAndPlugins_ScansBaseDirectory` | the base-directory scan, which Phase 3's shared-assembly filter will change |

**One test defect found and fixed during this work.** In the first version, the bug-1 test *passed*
against the buggy code — because bug 2's early return fired first in that layout, so the per-module
loop never ran and `Dependencies` was never scanned for the wrong reason. The three bug-1-sensitive
layouts now create `Modules/Plugins` so the two bugs cannot mask each other. This is exactly the
kind of false pass the plan's anti-tautology rule exists to catch.

`ConstantsTests` was moved into a new `ConstantsCollection` (`DisableParallelization = true`):
both classes mutate the static `Constants`, and xUnit parallelizes by collection.

### Items 1–5 — build system

- **CPM** via root `Directory.Packages.props`; `build/` and the `src`/`test` `Directory.build.*`
  shims removed. The lowercase-`b` shim only resolved on case-insensitive filesystems, so CI on
  Linux was fragile. (Correction: the `test` shim's *content* was rewritten in `b05332a` but the
  file itself survived under its old lowercase name until `729eee0` — see the review section below.)
- **TFMs**: `net8.0;net10.0` for libraries, `net10.0` for tests — replacing five TFMs, two of them
  long-EOL.
- **Version-pin bug fixed.** `Microsoft.Extensions.*` and the SignalR package are pinned per TFM in
  CPM. Proven in `project.assets.json`: net10.0 now resolves `10.0.12` where the old
  `MicrosoftFrameworkPkgVer` switch gave it `8.0.0`.
- **Analyzers**: StyleCop beta (unmaintained 2021) replaced with Meziantou 3.0.290, Rosynator
  5.0.0, Sonar 10.35.0.4138; NetAnalyzers 10.0.400 kept; the `SA1210` `NoWarn` workaround dropped.

### Item 6 — CI

The old pipeline could not run at all: `dotnet/core/sdk:3.1` cannot parse `.slnx` or build
`net8.0;net10.0`, and the lint step called `jb inspectcode HelloProject.sln` on a solution that does
not exist. It now builds and tests the whole solution on the SDK 10 image — examples included, so a
broken example fails the build. Every command was run locally before being written into the file.
Packaging is an explicit `dotnet pack` step on tags, so a build gate has no publishing side effects.
The ReSharper step is dropped rather than repaired: the analyzers now run in-build.

---

## Decisions taken, and why

These are judgement calls, not instructions from the plan. Flagging them so they can be overridden.

**1. The ~556 pre-existing analyzer findings are tracked, not fixed in Phase 0.** Fixing them
would be a behavior-changing refactor. In `Directory.Build.targets`, seven correctness/security-
adjacent rules (`MA0009`, `MA0134`, `S1699`, `S2139`, `S3881`, `S4036`, `S6444`) use
`WarningsNotAsErrors`: they print in Release without failing the gate. The other 37 rules stay
in `NoWarn` as a style-debt inventory; suppressed diagnostics do **not** print. Exit: review
MA0134/S1699/S3881 in Phase 2 (hosting/DI/lifetimes), MA0009/S6444 in Phase 3
(configuration/input; executed in Phase 4 — the renumbered plan), S2139 in Phase 4 (logging;
executed in Phase 6 — the renumbered plan), S4036 in Phase 5 (web/process launching),
and remove the remaining style suppressions in Phase 5. Remove exemptions only after their findings are fixed.

**2. Examples stay inside CPM.** The `examples/Directory.Build.props` exemption is from the
shared `Directory.Build.props` chain only: the nearer file does not import the root build props,
so examples keep their own `net8.0`, no analyzers, no warnings-as-errors, and `IsPackable=false`.
CPM itself remains enabled because the root `Directory.Packages.props` is still discovered; no
`examples/Directory.Packages.props` shadows it. Turning CPM off via a shadow was tried and
reverted: without central pinning, NuGet resolves the lowest version satisfying each edge and
drags in `Newtonsoft.Json 3.5.8`, `TopShelf 2.1.0.85` and `log4net 1.2.10` (all .NET Framework),
failing restore with NU1107. `CentralPackageTransitivePinningEnabled` remains off. CPM costs the
examples nothing today — the six current project files contain no `PackageReference`.

## Point 4 follow-up — examples CPM documentation (2026-10-28)

A-010 is corrected in the current migration guide and its round-12 response record. The examples exemption is from the shared `Directory.Build.props` settings, not from CPM: `examples/Directory.Build.props` does not import the root build props and sets `IsPackable=false`, while root `Directory.Packages.props` remains discovered and enables CPM. The current six example projects have no `PackageReference`; if one is added, its version belongs in the root central file. No build props or example project files changed.


**3. The ReSharper lint step is dropped, not repaired.** The analyzer set now runs in-build, so a
separate inspector would duplicate it.

---

## Corrections to the plan

The plan's Level 0 baseline was wrong three times. All verified against the live NuGet feed.

| Plan said | Actually | Consequence |
|---|---|---|
| `Newtonsoft.Json 13.0.1` | must be **≥ 13.0.3** | SignalR requires 13.0.3; 13.0.1 fails restore with a downgrade error |
| `SonarAnalyzer.CSharp 10.35.0` | **10.35.0.4138** | `10.35.0` is not a published build |
| `Microsoft.Testing.Extensions.CodeCoverage 18.10.1` | **18.11.0** | 18.10.1 is not published |

**One design assumption did not survive contact with the SDK.** xunit.v3 4.0.1 resolves to
`xunit.v3.mtp-v2` (Microsoft.Testing.Platform), and **MTP is mutually exclusive with VSTest on the
.NET 10 SDK** — referencing both fails the build outright. So `Microsoft.NET.Test.Sdk`,
`xunit.runner.visualstudio` and the `coverlet.*` collectors are all gone, not by preference. The
test project is `OutputType=Exe` with `xunit.v3` + the MTP coverage extension.

---

## ⚠️ Gotcha that will bite again

**Run `dotnet test` WITHOUT `--nologo`.** `--nologo` is a VSTest-only option. Under MTP it is
forwarded verbatim to the test app, which rejects it and exits 5 *before discovering any tests* —
reported misleadingly as a bare `Test run summary: Zero tests ran` with no explanation
(dotnet/sdk#55309). It cost a detour during P0. Documented in `test/Directory.Build.props` and
`bitbucket-pipelines.yml`.

Two smaller ones, both now encoded in the files themselves: `--` is illegal inside an XML comment, so
a CLI flag in a props comment silently invalidates the file (the error looks like a NuGet network
fault); and `NoWarn` as an *item* in `.props` is ignored by csc — it must be a *property* in
`.targets`.

### Defects found in review, after the phase was committed

**1. `test/Directory.build.props` was still tracked with a lowercase `b` (blocking).** Rewriting a
file's *content* does not change its *name*, so the git index kept the old casing and only Windows
hid it. On the Linux CI image MSBuild would not auto-import it, walk up to the root props, and
silently turn the test project into a `net8.0;net10.0` library with no `xunit.v3` and no
`OutputType=Exe` — the exact fragility the phase claimed to remove. Fixed with `git mv -f`, verified by cloning to a
fresh directory and confirming the checkout contains `Directory.Build.props`.

**Lesson: renaming a props file means `git mv`, and the check is `git ls-files` — on a
case-insensitive filesystem neither `ls` nor a Windows build can tell you the index is wrong.** A
fresh clone confirms *which name* is in the index; it does not demonstrate the Linux failure,
because a Windows checkout resolves either spelling to the same file. Reproducing that needs a
case-sensitive filesystem (or a Linux CI run), which is why the finding rests on the index entry
plus Microsoft's documented case-sensitivity — not on a local build result.

**2. `SymbolPackageFormat` was misspelled as `SymbolsPackageFormat`.** The property does not exist,
so NuGet used its default and emitted `.symbols.nupkg`; `snupkg` was never produced despite being
declared. Caught by comparing the declared value against the actual pack output. Now emits 9
`.snupkg`.

**The typo pre-dates P0.** `git show b05332a~1:build/common.prod.props` shows the deleted legacy
props file carried the same plural spelling, so the repo has never actually produced a `.snupkg`.
P0 carried the typo forward rather than introducing it. `docs/upgrade/00-Foundation.md` and
`09-Packaging.md` both specified it too — corrected, since P7 would otherwise reintroduce the bug
from the spec. (`09-Packaging.md` also contained the correct singular form further down, so the
spec contradicted itself.)

---

## Where P1 starts

P1 (the resolution seam) needs no design-gate phase first, unlike the old plan's Phase 0.5. It
introduces `ILightFramePaths` — one writer for config root, instance name, modules/plugins/
dependencies folders — sourced from `IConfiguration`, plus `IApplicationContext.Root`, with
`Constants` still working as a shim. `IApplicationSource` (P0) is unrelated and lands in P3.

P1 is where the 44 demoted analyzer rules start to matter: the code they flag includes the
`Environment.GetCommandLineArgs()` reads and `Environment.CurrentDirectory` path building that P1
replaces.
