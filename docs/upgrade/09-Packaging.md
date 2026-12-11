# Level 9 — Packaging, Versioning & CI/CD

## 9.1 Current state (verified)

`build/common.prod.props` already does a lot right:

- `Version=0.1.3`, `Deterministic=true`
- Library-only: `IsPackable`, `PublishRepositoryUrl`, `IncludeSymbols`,
  `SymbolPackageFormat=snupkg`, `GeneratePackageOnBuild` (Release+Library)
- `DeletePackage`/`CopyPackage` targets drop built `.nupkg`s into `outputs\packages`.

Weaknesses:

- **No `global.json`** pin, no CPM (Level 0) — versions hand-maintained; net9/net10 pin bug.
- **No GitVersion / Nerdbank.GitVersioning** — `Version` is hardcoded `0.1.3` in a props file.
- **No SourceLink `EmbedUntrackedSources`/repository metadata**, so PDB→source mapping isn't
  complete (only `PublishRepositoryUrl=true` is set).
- **TFMs include dead net6/net7/net9** (Level 0).
- **CI:** the repo ships a `bitbucket-pipelines.yml`; there is no GitHub Actions / NuGet publish
  pipeline automating pack + version bump + release. *(2026-12-11: the repository moved to GitHub;
  `.github/workflows/ci.yml` replaces the Bitbucket pipeline, see E.)*

---

## 9.2 Target state (modernized)

### A. Versioning — GitVersion (or Nerdbank.GitVersioning)

Let version come from git tags/commits instead of a hand-edited props constant:

```xml
<!-- Directory.Build.props -->
<PackageVersion>$(GitVersion_NuGetVersionV2)</PackageVersion>
<Version>$(GitVersion_MajorMinorPatch)</Version>
<AssemblyVersion>$(GitVersion_MajorMinorPatch).0</AssemblyVersion>
```

**Mechanism correction (measured 2026-10-15):** that snippet does not work as written.
`Directory.Build.props` is evaluated before any target runs, so `$(GitVersion_*)` is still empty
there — the values are produced by a target. `GitVersion.MsBuild` already sets `Version`,
`PackageVersion`, `AssemblyVersion`, `FileVersion` and `InformationalVersion` itself, so the
working form is to add the package and **delete** the per-project `<Version>` constants, letting
it inject them; do not re-add a `$(GitVersion_*)` mapping in props. Measured with
`GitVersion.MsBuild` 6.8.2: a `feature/*` branch yields `0.2.0-preview.N` from a
`next-version: 0.2.0` base, with no version written in any project file.

Another GitVersion 6 detail worth knowing before configuring it: **every** branch entry needs a
`regex`, including keys that are GitVersion's own defaults — a branch block without one fails the
build with `Branch configuration '<name>' is missing required configuration 'regex'`. And a branch
entry whose *key* does not match how the branch is named (`feature/` rather than `feature`) is
silently ignored, so the default label (`useBranchName`) is what you get instead of the one you
configured.

Branch-based semantics (`release/` → stable, `main` → `-preview`, PRs → `-preview.N`) remove the
`0.1.3`-editing workflow. Alternate: **Nerdbank.GitVersioning** with `version.json` at the root
(`"version": "0.1"`, `"publicReleaseRefSpec": ["^refs/heads/main"]`). Pick one and be consistent.

### B. Deterministic + SourceLink + symbols

```xml
<PropertyGroup>
  <Deterministic>true</Deterministic>
  <EmbedUntrackedSources>true</EmbedUntrackedSources>
  <PublishRepositoryUrl>true</PublishRepositoryUrl>
  <IncludeSymbols>true</IncludeSymbols>
  <SymbolPackageFormat>snupkg</SymbolPackageFormat>
  <ContinuousIntegrationBuild Condition="'$(CI)'=='true'">true</ContinuousIntegrationBuild>
</PropertyGroup>
```

`ContinuousIntegrationBuild=true` (set only in CI) makes builds fully deterministic and
reproducible. Keep snupkg; add repository URL/type metadata to every package.

### C. Package set (corrected — matches the real product, not the invented split)

| Package | Ships | Notes |
|---------|-------|-------|
| `Xpleria.LightFrame.Abstractions` | library | contracts only, `Microsoft.Extensions.*` abstractions |
| `Xpleria.LightFrame` | library | core: BaseApplication/base modules, DI, logging, ServiceFactory→generic host, new config layer |
| `Xpleria.LightFrame.Web` | library | ASP.NET Core + SignalR (minimal APIs, JSON hub protocol) |
| `Xpleria.LightFrame.Web.Abstractions` | library | web contracts |
| `Xpleria.LightFrame.SelfHost` | library | generic-host self-host |
| `Xpleria.LightFrame.Cloud` | library | generic-host cloud |
| `Xpleria.LightFrame.NLog` | library | NLog provider |
| `Xpleria.LightFrame.Topshelf` | library | `[Obsolete]` compat |
| `Xpleria.LightFrame.SelfHost.Topshelf` | library | `[Obsolete]` compat |

**Planned new packages (opt-in):** `Xpleria.LightFrame.Configuration`,
`Xpleria.LightFrame.Logging.Serilog`, `Xpleria.LightFrame.Observability`,
`Xpleria.LightFrame.NewtonsoftJson` (compat). The YAML package is deferred; review the public
format-extension contract before 1.0.

`Abstractions` is the only package everyone depends on; keep its dependency set minimal (Level 0).

### D. Analyzers/package metadata

- Analyzers (`Meziantou`, `Roslynator`, `Sonar`) are `<PrivateAssets>all</PrivateAssets>` so they
  never leak into consumers (Level 0).

  **Correction (measured 2026-10-15):** that list was incomplete. `Microsoft.CodeAnalysis.NetAnalyzers`
  is referenced in the root `Directory.Build.props` *without* `PrivateAssets`, so it shipped as a
  `<dependency>` of all twelve packages — visible in each packed `.nuspec` — even though its
  `exclude` attribute kept its analyzer assets out of consumers. It now carries
  `<PrivateAssets>all</PrivateAssets>` like the other three, and the dependency no longer
  appears. When auditing this, read the nuspec of a packed output rather than the props file: the
  leak is invisible in `Directory.Build.props` and obvious in `.nuspec`.
- **Optional:** a separate `Xpleria.LightFrame.Analyzers` package of public Roslyn analyzers for
  consumers — only if you want to ship rules to your users; not required by the core.

### E. Publishing & CI (Bitbucket Pipelines, and optionally GitHub Actions)

> **2026-12-11: done on GitHub Actions.** The repository moved to `github.com/xpleria/Xpleria.LightFrame`.
> `.github/workflows/ci.yml` ports the Bitbucket pipeline job for job: build and test on
> `ubuntu-latest` **and** `windows-latest`, the TypeScript client, pack on `release/*` and tags,
> and publish on a tag gated by the `PUBLISH_ENABLED` repository variable and the `NUGET_API_KEY`
> secret. SourceLink is `Microsoft.SourceLink.GitHub`. `bitbucket-pipelines.yml` is removed. The text
> below is the pre-move plan.

Bitbucket Pipelines:
1. job `build`: restore + build net8/net10 (Release, `-p:TreatWarningsAsErrors=true`).
2. job `test`: `dotnet test` with coverlet + ReportGenerator; enforce thresholds (Level 8).
3. job `pack`: GitVersion → `dotnet pack` → snupkg.
4. on a tag: publish packages to NuGet.org with the API key from a **secured repository
   variable**. `release/*` packs but does not publish, so a release can be inspected before the
   tag. The step fails loudly when the variable is absent, rather than passing green with nothing
   published. For CPM bump PRs: Dependabot is a GitHub product and this repository is on
   Bitbucket Cloud, so the configurable bot here is **Renovate** (`renovate.json` at the root,
   which reads `Directory.Packages.props` directly); the Renovate app has to be enabled for the
   repository for that file to take effect.

Growing the project? Mirror to GitHub Actions with the same matrix (`net8.0;net10.0`,
`windows-latest` for the Windows/service paths). Keep one source of truth for versions (GitVersion).

---

## 9.3 Migration steps

1. Add GitVersion (or NB.GitVersioning `version.json`); remove the hardcoded `Version=0.1.3`.
2. Enable `EmbedUntrackedSources`, `ContinuousIntegrationBuild`, repo URL metadata; keep snupkg.
3. Reduce TFMs to `net8.0;net10.0` (libraries) / `net10.0` (tests).
4. Split version responsibility out of `common.prod.props` into CPM (Level 0).
5. Add the pack+publish steps to `bitbucket-pipelines.yml`; wire Dependabot for CPM.

---

## 9.4 Verification checklist

- [ ] `dotnet pack` yields deterministic packages with snupkg symbols + SourceLink mapping.
- [ ] Version derives from git (tag `v0.1.4` → package `0.1.4`, `main` → `0.1.4-preview.N`).
- [ ] Net8/net10 packages restore clean with CPM; no dead TFMs.
- [ ] CI builds Release with warnings-as-errors, runs tests+coverage, then packs and publishes to
      NuGet on release tag.
- [ ] Package graph verified: `Abstractions` has minimal deps; analyzers are `PrivateAssets`.