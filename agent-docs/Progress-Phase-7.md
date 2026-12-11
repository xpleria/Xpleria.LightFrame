# Progress — Phase 7: Packaging, versioning & publishing

> Status: **implemented and gated.** Plan: `agent-docs/Phase-Plan.md` §Phase 7. Spec:
> `docs/upgrade/09-Packaging.md` (Level 9). Phase 6 (Parts A and B) landed in `99ce9ac` and
> `01d9f15`.
>
> Gate from the plan: *GitVersion, SourceLink/signing, `dotnet pack` (decoupled from build, per P0),
> publish on tag, Dependabot.*

## What lands

| Item | Where |
|---|---|
| **Versioning from git.** `GitVersion.MsBuild` 6.8.2 computes the version at build time from `GitVersion.yml`; the hand-edited `<Version>0.1.0</Version>` is **removed from all twelve csproj**, and every package in one pack shares one version. Measured mappings below | `GitVersion.yml` (new), `Directory.Build.props`, `Directory.Packages.props`, the twelve `src/*/*.csproj` |
| **SourceLink.** `Microsoft.SourceLink.Bitbucket.Git` 10.0.400 — `PublishRepositoryUrl` alone sets the URL but embeds no mapping, because the mapping comes from the host-specific provider. Verified by reading the `.pdb` inside a packed `.snupkg` for the source mapping | `Directory.Build.props`, `Directory.Packages.props` |
| **Deterministic CI builds.** `EmbedUntrackedSources=true`, and `ContinuousIntegrationBuild=true` **only** when `CI` is set (Bitbucket sets it). Set at props-evaluation time, so it cannot be conditional on anything GitVersion produces | `Directory.Build.props` |
| **Analyzer leak fixed.** `Microsoft.CodeAnalysis.NetAnalyzers` gained `PrivateAssets=all`. It was shipping as a `<dependency>` of all twelve packages — visible in every packed `.nuspec`, invisible in the props file | `Directory.Build.props` |
| **Publishing pipeline.** `clone: depth: full` on every step that builds (a shallow clone silently produces a *different* version), `release/*` packs without publishing (so a release can be inspected first), and the tag pipeline packs then *may* publish — gated by the `PUBLISH_ENABLED` repository variable (documented as off at the original Phase-7 snapshot; its current external value was not checked here): see the publishing decision below | `bitbucket-pipelines.yml` |
| **Dependency bot.** `renovate.json`, grouping the analyser set, minor/patch bumps, and OpenTelemetry (which is versioned per-package by API shape and wants a deliberate look). Dependabot is a GitHub product and this repository is on Bitbucket Cloud, so Renovate is the configurable bot here | `renovate.json` (new) |

## Gate (verified)

- `dotnet build Xpleria.LightFrame.slnx -c Release -t:Rebuild` → **0 errors, 28 warnings**, the same
  three families (S1133, S2139, S4036) as before this phase.
- `dotnet test Xpleria.LightFrame.slnx -c Release` → **217/217** on net8.0 and net10.0. No test
  changed in this phase: the phase is build- and packaging-side.
- `dotnet pack Xpleria.LightFrame.slnx -c Release` → **12** `.nupkg` + **12** `.snupkg`, and every
  one of the twelve carries the **same** git-derived version `0.2.0-preview.1` (before: twelve
  hand-written `0.1.0`).
- Packed-nuspec audit of those twelve: **no package lists
  `Microsoft.CodeAnalysis.NetAnalyzers`** any more; `Xpleria.LightFrame.Observability` still
  declares its framework reference and its seven dependencies per TFM leg.
- The `.pdb` inside a packed `.snupkg` carries a source mapping (the SourceLink provider is
  active).
- `bitbucket-pipelines.yml` parses and resolves to `branches = main, master, release/*`,
  `tags = *.*.*`, with the publish step present **only** on the tag pipeline (checked by parsing
  the YAML, not by reading it); `renovate.json` parses.
- **Version mappings, measured** (packing one project and reading the resulting file name, with
  `.git/gitversion_cache` moved aside first — a stale cache reports the previous branch's version):

  | Ref | Version | Matches the spec's criterion |
  |---|---|---|
  | `feature/modernization`, untagged | `0.2.0-preview.1` | the label from `GitVersion.yml`, not the branch name |
  | `main` untagged | `0.2.0-preview.73` | `main → 0.1.4-preview.N` ✔ |
  | `main` with tag `v0.2.0` on its commit | **`0.2.0`** | tag `v0.1.4 → 0.1.4` ✔ — stable, no label, no suffix |

  The two `main` rows are why the acceptance criterion holds: it is a statement about the *release
  branch*. The tag was created and deleted for the measurement; the repository's tags are back to
  `phase-0`/`phase-1`, and no branch was left behind.

## Decisions recorded (with the rejected option)

1. **GitVersion, not Nerdbank.GitVersioning** — the plan names GitVersion and the spec's checklist
   names GitVersion's exact semantics (tag → stable, `main` → `-preview.N`), so the alternate would
   have contradicted the acceptance criterion. Configured with `next-version: 0.2.0` and
   `mode: ContinuousDelivery`; `label: preview` on main/feature/pull-request, `label: ''` (stable)
   on `release/*`. Measured: those are the versions the table above reports, so a release is
   `git tag v0.2.0` on `main` and nothing else.
2. **The base version lives in `GitVersion.yml`, not in git tags.** This repository's tags are
   progress markers (`phase-0`, `phase-1`), not releases, so there is no SemVer tag to derive from.
   The alternative — inventing a tag history to bootstrap — would write release history that never
   happened.
3. **The version mapping is not re-stated in `Directory.Build.props`,** even though the spec's
   snippet does exactly that. `Directory.Build.props` is evaluated before any target runs, so
   `$(GitVersion_*)` is empty there; `GitVersion.MsBuild` injects `Version`/`PackageVersion`/
   `AssemblyVersion`/`FileVersion`/`InformationalVersion` itself. The spec has been corrected in
   place.
4. **`release/*` packs but does not publish.** Publishing is a tag's job, so a release candidate
   exists as a pipeline artifact to inspect before the tag is cut. The rejected option — publishing
   on the branch as well — makes the published set depend on branch pushes.
5. **Publishing is deferred, and off by an explicit switch rather than by having no key.** The
   step first checks `PUBLISH_ENABLED`; while it is unset, the push is skipped with a message and the
   run stays green, because "a tag that publishes nothing" is the *intended* state until the release
   checks are complete. Once it is on, a missing `NUGET_API_KEY` fails the pipeline: that combination
   is a misconfiguration. The rejected option — leaving the step live and relying on not tagging —
   makes the published set depend on nobody cutting a tag by accident.
6. **Renovate rather than Dependabot.** The spec allows either; Dependabot does not exist outside
   GitHub.
7. **Retain `net8.0` for now; review the policy before the first stable release.** Owner decision
   (2026-10-19): .NET 8 reaches end of support on November 10, 2026, but that date triggers review
   and documentation, not automatic TFM removal. Keeping net8.0 lets legacy applications adopt
   LightFrame without upgrading first; .NET 10 remains the current LTS target through November
   2028. Continue targeting `net8.0;net10.0` and validating both library/test targets. The six
   examples remain on their own `net8.0` target under the existing examples policy and are compiled
   by the whole-solution CI. Reassess before the first stable release and periodically; remove net8.0
   only if maintenance cost, dependency support, or consumer benefit justifies it. This supersedes the earlier recommendation to schedule removal immediately
   after the support cutoff. See `Owner-Decisions-2026-10-19.md`.
8. **Examples are left alone.** They sit outside the root `Directory.Build.props` by design
   (own TFM, no analyzers, `IsPackable=false`), so GitVersion does not version them and the
   `0.1.2` in one example csproj is inert — it is not packed.

## Things a reviewer must not take on trust

- **`$(GitVersion_*)` is not readable while `Directory.Build.props` is evaluated.** Adding the
  spec's snippet produces an empty `Version`. The working form is the package plus removing the
  per-project constants.
- **The branch entry's *key* matters as much as its `regex`.** A `feature/` key instead of
  `feature` was silently ignored and GitVersion fell back to its own default label
  (`useBranchName`), which produced `0.2.0-modernization.1` — a plausible-looking version that was
  measurably not the configured one. Every branch entry also needs an explicit `regex`: without one
  GitVersion 6 fails the build outright with `Branch configuration '<name>' is missing required
  configuration 'regex'`.
- **A stale GitVersion cache silently reports another branch's version.** The computation is cached
  under `.git/gitversion_cache` keyed by commit, so measuring a branch change means clearing
  `.git/gitversion_cache` first; otherwise the previous measurement is what you read.
- **The version depends on the branch as much as the tag.** Tagging a *feature* branch commit
  produce `0.2.1-preview.1`, not the tag's `0.2.0` — GitVersion reports the *next* version there,
  which is correct (a release is not cut from a feature branch) but reads like a bug if you probe
  the tag on the branch you happen to be on. Measure on `main`. That is also why the release flow
  is "tag `main`", not "tag whatever HEAD is".
- **The publish step has never run, and no version has ever been published.**
  **Publishing is deferred by decision** (2026-10-15) until the release checks and verification are
  complete, so the step is additionally gated on the `PUBLISH_ENABLED` repository variable, which is
  not set. A tag therefore packs and stops, with the artifacts left for inspection. What *is*
  verified is that the YAML resolves correctly, that the guard is reached, and that
  `dotnet nuget push` is invoked with `--skip-duplicate` against nuget.org once enabled. The push
  itself — and the "signed/published packages" end of the level-9 checklist — is **not** proven by
  this phase, and is not meant to be until the checks are done.
- **`ContinuousIntegrationBuild=true` pins source paths.** It is deliberately conditional on `CI`,
  because it is wrong for an interactive build; a reviewer running the pipeline locally without
  `CI=true` will get a different (still valid) build.

## Owner decisions and deferred work

1. **YAML remains unsupported.** Owner ruling (2026-10-19): remove `ConfigFileFormat.Yaml`; retain `ConfigFileFormat` as a documented future extension point and revisit its extension contract before 1.0. Do not create `Xpleria.LightFrame.Configuration.Yaml` until a real consumer needs and can validate the complete read/write/repair/reload lifecycle. Implemented: the enum exposes JSON only; tests pin the enum surface and fail-fast unknown-format behavior.
2. **Newtonsoft extraction remains deferred, not abandoned.** The required inventory is complete: the
   new Configuration package is Newtonsoft-free, while core directly depends on Newtonsoft through
   legacy serialization code and public types. No extraction was made. The owner boundary choice remains
   a pre-1.0 decision; evidence and a non-owner recommendation are in
   `Newtonsoft-Core-Boundary-Inventory.md`.
3. **Package signing is deferred.** Do not block development on signing. Before publishing, assess
   registry, consumer, and organizational provenance requirements; this is not a permanent decision
   never to sign.
4. **Publishing itself remains deferred** by the earlier owner decision and structurally off via
   `PUBLISH_ENABLED` until release checks are complete. The step is authored, not exercised; nothing
   has ever been published.
5. **`dotnet pack` output is not sorted into `outputs/packages` locally.** The pipeline's pack step
   writes there; a local `dotnet pack` writes to each project's `bin/Release` unless `-o` is given.
   That mirrors P0's deliberate decoupling and needs no change, but it is why a local pack and a
   pipeline pack are in different places.
6. **Configuration schema discovery is implemented.** `IComponentConfig.SchemaResourceName` optionally
   names a hand-authored embedded JSON resource in the config implementation assembly. Missing
   resources are omitted; invalid JSON Schemas fail fast under the selected dialect with
   component/resource context. `SettingsHub.GetSchemaList()` merges schemas only for `UserEditable` configs with the legacy
   list, keyed by settings type full name. Generated schemas and broad provider abstractions remain deferred; see
   `Progress-Phase-4.md` and `Owner-Decisions-Resolution-2026-10-19.md`.
7. **Future component-config migrations are settled as component-owned.** LightFrame owns loading,
   binding, repair and the existing one-time legacy migration; it adds no version metadata or
   migration engine until an actual configuration-shape change establishes the needed semantics.
   See `Owner-Decisions-Resolution-2026-10-19.md`.

## Files touched by Phase 7

`GitVersion.yml` (new), `renovate.json` (new), `bitbucket-pipelines.yml`,
`Directory.Build.props`, `Directory.Packages.props`,
the twelve `src/*/*.csproj` (version constants removed), `docs/upgrade/09-Packaging.md`
(three mechanism corrections).

## Next

- Publishing remains deferred until release checks are complete. When authorized, set the
  `NUGET_API_KEY` and `PUBLISH_ENABLED` repository variables, then cut `v0.2.0` on `master` (the
  remote's default branch, which GitVersion's `main` entry already covers via
  `^master$|^main$`). Until then a tag packs and stops.
- Before the first stable release, settle the Newtonsoft/core dependency boundary and revisit the public configuration-format extension contract. The Newtonsoft inventory is complete; its owner decision remains open (see `Newtonsoft-Core-Boundary-Inventory.md`). YAML implementation remains deferred.
- Before enabling publication, assess signing requirements. Schema discovery is implemented; generated schemas remain deferred. The migration-ownership decision is settled (component-owned, with
  version metadata deferred until a real shape change). The S2139 exemption exit was resolved in
  the Phase 6 follow-up (`agent-docs/Progress-Phase-6.md`).

## Owner-authorized point 6 assessment — pre-release decision gates (2026-10-28)

Point 6 was authorized after point 5. Its remaining scope is owner-held decisions; this assessment does not approve a new public API, a breaking package-boundary change, author signing, or publication. No P6 source, package, pipeline, or signing changes have been made.

- **Newtonsoft/core boundary:** `Newtonsoft-Core-Boundary-Inventory.md` establishes that core's legacy public types and `BaseApplication` persistence still depend on Newtonsoft, while the new Configuration package does not. The inventory's retain-vs-isolate alternatives are recommendations, not an owner decision. Choose whether to retain Newtonsoft in core through 1.0 or make a pre-1.0 breaking move/removal of the complete legacy surface.
- **Format-extension contract:** the owner-approved 2026-10-19 resolution removed `ConfigFileFormat.Yaml`, retained `ConfigFileFormat` as a future extension point, and deferred YAML until a real consumer can validate the full lifecycle. Current code exposes JSON only; `IComponentConfig.Format` participates in file identity, `ComponentConfigBinder` adds files through `AddJsonFile`, and `ConfigLifecycleManager` implements JSON parsing/writing/quarantine only. There is no consumer-registerable format-provider API. Clarify whether the future extension point means LightFrame-owned built-in formats only or a third-party provider contract; no provider abstraction has been added.
- **Signing assessment:** the pipeline targets NuGet.org and gates publish on `PUBLISH_ENABLED`; its current external value was not inspected. The repository has no package-signing configuration. Microsoft Learn states NuGet.org automatically repository-signs uploaded packages; author signing is an additional provenance/integrity control, requires a registered signing certificate for signed publication, and may become mandatory for an account/package when a signer certificate is registered. The repository contains no customer or organizational policy; confirm whether any such requirement applies. References: <https://learn.microsoft.com/en-us/nuget/reference/signed-packages-reference> and <https://learn.microsoft.com/en-us/nuget/create-packages/sign-a-package>.

**Implementation boundary:** current-owner choices are required before changing the Newtonsoft package boundary or defining a public custom-format contract. No publication is authorized. The independent point-six audit will run after those choices and any resulting implementation are complete.

## Owner-authorized point 4 follow-up — package README metadata (2026-10-28)

A-006 is resolved for local package output. `Directory.Build.targets` sets `PackageReadmeFile=README.md` for packable projects and includes the repository root README at package root. That shared README now has package-selection guidance and lists the 12 shipping package IDs. A Release pack into the Hermes scratch directory succeeded with 12 `.nupkg` and 12 `.snupkg`; inspecting every `.nuspec` and archive verified `<readme>README.md</readme>` and a non-empty `README.md` in all 12 packages. No missing-readme warning appeared. The expected non-packable-example warning and existing S1133 diagnostics remain. The package-readme metadata portion was verified by pack only; nothing was published. Full build/test verification follows below. The independent read-only point-4 audit completed 2026-10-28 with no blockers or logic errors; the reviewer did not build or run tests.

### Final build/test verification (2026-10-28)

- Release rebuild: `dotnet build Xpleria.LightFrame.slnx --no-restore --configuration Release -t:Rebuild` — succeeded with 0 errors and 8 existing S1133 warning instances.
- Release suite: `dotnet test Xpleria.LightFrame.slnx --no-build --configuration Release --coverage --results-directory C:/Users/illus/AppData/Local/hermes/cache/scratch/lightframe-point4-tests/release` — 299 passed, 0 failed/skipped across net8.0 and net10.0.
- Debug rebuild: `dotnet build Xpleria.LightFrame.slnx --no-restore --configuration Debug -t:Rebuild` — succeeded with 0 errors and 8 existing S1133 warning instances.
- Debug suite: `dotnet test Xpleria.LightFrame.slnx --no-build --configuration Debug --coverage --results-directory C:/Users/illus/AppData/Local/hermes/cache/scratch/lightframe-point4-tests/debug` — 299 passed, 0 failed/skipped across net8.0 and net10.0.
- This closes point 4's pending local test evidence. The independent reviewer did not run these commands.
