# Level 9 — Packaging, Versioning & CI/CD

## 9.1 Current state (verified)

`build/common.prod.props` already does a lot right:

- `Version=0.1.3`, `Deterministic=true`
- Library-only: `IsPackable`, `PublishRepositoryUrl`, `IncludeSymbols`,
  `SymbolsPackageFormat=snupkg`, `GeneratePackageOnBuild` (Release+Library)
- `DeletePackage`/`CopyPackage` targets drop built `.nupkg`s into `outputs\packages`.

Weaknesses:

- **No `global.json`** pin, no CPM (Level 0) — versions hand-maintained; net9/net10 pin bug.
- **No GitVersion / Nerdbank.GitVersioning** — `Version` is hardcoded `0.1.3` in a props file.
- **No SourceLink `EmbedUntrackedSources`/repository metadata**, so PDB→source mapping isn't
  complete (only `PublishRepositoryUrl=true` is set).
- **TFMs include dead net6/net7/net9** (Level 0).
- **CI:** the repo ships a `bitbucket-pipelines.yml`; there is no GitHub Actions / NuGet publish
  pipeline automating pack + version bump + release.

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
`Xpleria.LightFrame.Configuration.Yaml`, `Xpleria.LightFrame.Logging.Serilog`,
`Xpleria.LightFrame.Observability`, `Xpleria.LightFrame.NewtonsoftJson` (compat).

`Abstractions` is the only package everyone depends on; keep its dependency set minimal (Level 0).

### D. Analyzers/package metadata

- Analyzers (`Meziantou`, `Roslynator`, `Sonar`) are `<PrivateAssets>all</PrivateAssets>` so they
  never leak into consumers (Level 0).
- **Optional:** a separate `Xpleria.LightFrame.Analyzers` package of public Roslyn analyzers for
  consumers — only if you want to ship rules to your users; not required by the core.

### E. Publishing & CI (Bitbucket Pipelines, and optionally GitHub Actions)

Bitbucket Pipelines:
1. job `build`: restore + build net8/net10 (Release, `-p:TreatWarningsAsErrors=true`).
2. job `test`: `dotnet test` with coverlet + ReportGenerator; enforce thresholds (Level 8).
3. job `pack`: GitVersion → `dotnet pack` → snupkg.
4. on tag/`release/` branch: publish packages to NuGet.org with the API key from a repository
   variable. Add Dependabot/Renovate (or Bitbucket's own dep bot) for CPM bump PRs.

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