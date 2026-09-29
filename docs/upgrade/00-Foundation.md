# Level 0 — Foundation: Project Structure & Build System

## 0.1 Current state (verified)

The repo does **not** use Central Package Management. Versioning and properties are centralized
by hand in `build/` files that each project imports through thin `src/` / `test/`
`Directory.build.props` / `Directory.build.targets`. No `global.json` exists. The real values
(some differ from the previous doc):

**`build/common.props`** — shared for every project:

| Property / package | Actual value | Assessment |
|--------------------|--------------|------------|
| `LangVersion` | `14.0` | modern (C# 14) ✓ |
| `Nullable` / `ImplicitUsings` | `enable` / `enable` | modern ✓ |
| `EnforceCodeStyleInBuild` / `GenerateDocumentationFile` | `true` / `true` | ✓ |
| `NoWarn` | `SA1210` (namespace sort) | StyleCop-only workaround |
| Debug | `DebugType=full`, `DebugSymbols=true` | ✓ |
| Release | `TreatWarningsAsErrors=true` | ✓ |
| `StyleCop.Analyzers` | **`1.2.0-beta.556`** | ❌ unmaintained 2021 beta — replace (Level 0.5) |
| `Microsoft.CodeAnalysis.NetAnalyzers` | **`10.0.400`** | ✓ aligned to SDK |
| `Mono.Options` | **`6.12.0.148`** | ❌ legacy CLI — replace (Level 3/5) |
| `Newtonsoft.Json` | **`13.0.1`** | ❌ replace with `System.Text.Json` (Level 3) |
| `Topshelf` | **`4.3.0`** | ❌ obsolete hosting (Level 5) |
| `MicrosoftFrameworkPkgVer` | `6.0.0`(net6) `7.0.0`(net7) `8.0.0`(net8) **`8.0.0`(net9) `8.0.0`(net10)** | ❌ **version-pin bug**: net9 and net10 both pinned to 8.0.0 |

**`build/common.prod.props`** (production, imported by `src/`):

- `<TargetFrameworks>net6.0;net7.0;net8.0;net9.0;net10.0</TargetFrameworks>`
- `OutputType=Library`, `Version=0.1.3`
- `Deterministic=true`, `EnableNETAnalyzers=true`, `GenerateDocumentationFile=true`
- Library-only: `IsPackable`, `PublishRepositoryUrl`, `IncludeSymbols` + `SymbolsPackageFormat=snupkg`
- Release+Library: `GeneratePackageOnBuild`; then `DeletePackage` + `CopyPackage` targets push
  builds into `outputs\packages`.

**`build/common.test.props`** (imported via `test/Directory.build.props`):

- `TargetFrameworks=net10.0` (tests build net10 only — good, but note the library still
  multi-targets net6–net10)
- coverlet 6.0.4, Microsoft.NET.Test.Sdk 17.14.1, xunit 2.9.3, xunit.runner.visualstudio 3.1.4,
  ReportGenerator 4.8.13 (**duplicated line** — copy-paste debt)
- Test projects are detected by `$(MSBuildProjectName.EndsWith('.UnitTest'))`.

### 0.1.1 The version-pin bug (must fix first)

`build/common.props` sets `MicrosoftFrameworkPkgVer` from `$(TargetFramework)`, but maps both
`net9.0` **and** `net10.0` to `8.0.0`. Any project targeting net10 pulls `Microsoft.Extensions.*
8.0.0`, missing net10 fixes/performance and risking runtime conflicts. The other TFM's packages
are also behind (net8 should be 8.0.31+, not just "8.0.0" semver with no patch). Fix by removing
this hardcoded switch entirely and using Central Package Management with a version per TFM (0.3).

---

## 0.2 Target framework strategy (as of Sept 2026)

Current official support state (Microsoft, September 2026):

| Version | Type | Phase | End of support | Verdict for the library |
|---------|------|-------|----------------|-------------------------|
| .NET 10 | LTS | **Active** | Nov 14, 2028 | ✅ **Primary target** |
| .NET 8 | LTS | Maintenance | Nov 10, 2026 | ✅ Keep as compatibility TFM (EOL ~6 weeks out) |
| .NET 9 | STS | Maintenance | Nov 10, 2026 | ❌ Drop (EOL) |
| .NET 7 | STS | out | May 14, 2024 | ❌ Drop (dead) |
| .NET 6 | LTS | out | Nov 12, 2024 | ❌ Drop (dead) |
| .NET 11 | STS | RC1 (Sept 8, 2026) | — | ⏸ Do not target in stable packages yet |

### Required: one `TargetFrameworks` line

```xml
<!-- build/common.prod.props (production projects) -->
<TargetFrameworks>net8.0;net10.0</TargetFrameworks>
```

- **net10.0** — the active LTS: primary build, all new features, NativeAOT/trim, C# 14.
- **net8.0** — compatibility until it leaves support in Nov 2026; after that, multi-target
  collapses to `net10.0` (or you add the then-current `.NET 12` LTS if it has shipped).

The **previous doc's advice ("target net8.0;net9.0", "net10 is preview") is outdated** — .NET 9
is already in maintenance (EOL Nov 2026) and .NET 10 is the active LTS. Follow the table above.

Tests keep **net10.0 only** (already correct in `common.test.props`).

---

## 0.3 Central Package Management (CPM) + root convention

Move version control from hand-maintained `build/common.props` switches to CPM, discovered
automatically by MSBuild from the repo root.

### Required files at repo root

**`Directory.Packages.props`** (root):

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
    <CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>
  </PropertyGroup>

  <!-- net10.0 dependencies (the primary TFM) -->
  <ItemGroup Label="net10.0">
    <PackageVersion Include="Microsoft.Extensions.DependencyInjection" Version="10.0.12" />
    <PackageVersion Include="Microsoft.Extensions.Configuration" Version="10.0.12" />
    <PackageVersion Include="Microsoft.Extensions.Logging" Version="10.0.12" />
    <PackageVersion Include="Microsoft.Extensions.Options.ConfigurationExtensions" Version="10.0.12" />
    <PackageVersion Include="Microsoft.Extensions.Diagnostics.HealthChecks" Version="10.0.12" />
  </ItemGroup>

  <!-- Dependencies that must be versioned per TFM go in per-TFM props, not here -->
  <ItemGroup>
    <PackageVersion Include="NLog.Extensions.Logging" Version="6.2.1" />
    <PackageVersion Include="Serilog.Extensions.Hosting" Version="10.0.0" />
    <PackageVersion Include="System.CommandLine" Version="2.0.12" />
    <PackageVersion Include="YamlDotNet" Version="18.1.0" />
    <PackageVersion Include="Scrutor" Version="7.0.0" />
    <PackageVersion Include="OpenTelemetry" Version="1.19.1" />
    <PackageVersion Include="OpenTelemetry.Exporter.OpenTelemetryProtocol" Version="1.19.1" />
    <PackageVersion Include="OpenTelemetry.Extensions.Hosting" Version="1.19.1" />

    <PackageVersion Include="Meziantou.Analyzer" Version="3.0.290" />
    <PackageVersion Include="Roslynator.Analyzers" Version="5.0.0" />
    <PackageVersion Include="SonarAnalyzer.CSharp" Version="10.35.0" />

    <PackageVersion Include="xunit.v3" Version="4.0.1" />
    <PackageVersion Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
    <PackageVersion Include="coverlet.collector" Version="6.0.4" />
    <PackageVersion Include="coverlet.msbuild" Version="6.0.4" />
    <PackageVersion Include="Testcontainers" Version="4.15.0" />
    <PackageVersion Include="Microsoft.AspNetCore.Mvc.Testing" Version="10.0.12" />
  </ItemGroup>
</Project>
```

> Because the library multi-targets `net8.0;net10.0`, Microsoft.Extensions packages must not be
> a single version. Put a **per-TFM override** in each project or a `Directory.Build.props`
> condition (net8.0 → 8.0.x, net10.0 → 10.0.x) rather than a flat CPM version. This is exactly
> where the current `MicrosoftFrameworkPkgVer` bug lives — CPM with conditions replaces it.

**`Directory.Build.props`** (root) — common properties for ALL projects, replacing most of
`build/common.props`:

```xml
<Project>
  <PropertyGroup>
    <LangVersion>14.0</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
    <GenerateDocumentationFile>true</GenerateDocumentationFile>
    <DebugType Condition="'$(Configuration)'=='Debug'">full</DebugType>
    <TreatWarningsAsErrors Condition="'$(Configuration)'=='Release'">true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
```

**`global.json`** (root):

```json
{
  "sdk": {
    "version": "10.0.400",
    "rollForward": "latestFeature",
    "allowPrerelease": false
  }
}
```

`Directory.Packages.props`, `Directory.Build.props`, `Directory.Build.targets`, and
`global.json` are auto-discovered by MSBuild walking up the tree — **no explicit `<Import>`**
in any `.csproj`.

### Migration steps

1. Create `Directory.Packages.props`, `Directory.Build.props`, `Directory.Build.targets`,
   `global.json` at the repo root.
2. Port common properties from `build/common.props` into `Directory.Build.props`.
3. Port versions into `Directory.Packages.props` (CPM); move per-TFM `MicrosoftFrameworkPkgVer`
   overrides into a conditional block that fixes the net9/net10 → 8.0.0 bug.
4. Port Release-only pack/symbol/`DeletePackage`/`CopyPackage` from `common.prod.props` into
   `Directory.Build.props` under `Condition="'$(Configuration)'=='Release'"` (or a
   `Directory.Build.targets`).
5. Port test props into `Directory.Build.props` under
   `Condition="'$(MSBuildProjectName.EndsWith('.UnitTest'))'"`.
6. Delete the `build/` folder and the `src/` / `test/` `Directory.build.props|targets` shims.
7. Verify `dotnet build` succeeds with zero explicit imports in any `.csproj`.

---

## 0.4 Project-level `.csproj` (minimal)

With CPM + root props, each project only declares **what it uniquely owns**:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <Description>A lightweight framework for .NET applications.</Description>
    <!-- Version, TFMs, Nullable, LangVersion all inherited -->
  </PropertyGroup>

  <ItemGroup>
    <!-- No Version= attribute; resolved centrally. No edits here when versions bump. -->
    <PackageReference Include="Microsoft.Extensions.Logging.Console" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\Xpleria.LightFrame.Abstractions\Xpleria.LightFrame.Abstractions.csproj" />
  </ItemGroup>
</Project>
```

---

## 0.5 Analyzer package upgrade

### Current (problematic)

```xml
<PackageReference Include="StyleCop.Analyzers" Version="1.2.0-beta.556" />
```

`StyleCop.Analyzers 1.2.0-beta.556` is an unmaintained 2021 beta. Keep `Microsoft.CodeAnalysis.
NetAnalyzers` (10.0.400, aligned to the SDK) and add modern, maintained analyzers:

```xml
<PackageReference Include="Meziantou.Analyzer" Version="3.0.290" />
<PackageReference Include="Roslynator.Analyzers" Version="5.0.0" />
<PackageReference Include="SonarAnalyzer.CSharp" Version="10.35.0" />
<!-- (already present, keep:) -->
<PackageReference Include="Microsoft.CodeAnalysis.NetAnalyzers" Version="10.0.400" />
```

Mark analyzer + codegen packages `<PrivateAssets>all</PrivateAssets>` so they don't leak into
consumers or the package graph. Remove the `SA1210` `NoWarn` workaround once StyleCop is gone.

---

## 0.6 Verification checklist (Level 0)

- [ ] `Directory.Packages.props`, `Directory.Build.props`, `Directory.Build.targets`,
      `global.json` exist at repo root; `build/` and the `src/test` `Directory.build.*` shims deleted.
- [ ] `TargetFrameworks` = `net8.0;net10.0` for libraries; `net10.0` for tests; net6/net7/net9 dropped.
- [ ] `MicrosoftFrameworkPkgVer` bug gone — net9/net10 no longer resolve `8.0.0`.
- [ ] No explicit `<Import>` and no `Version=` in any `.csproj`.
- [ ] `global.json` pins SDK `10.0.400`; `dotnet build /t:Rebuild` clean.
- [ ] StyleCop beta removed; Meziantou/Roslynator/Sonar + NetAnalyzers active in Release
      `TreatWarningsAsErrors`.
- [ ] Strong: `Deterministic=true`, XML docs generated, SourceLink (`PublishRepositoryUrl`,
      `IncludeSymbols`, `snupkg`) verified on the produced package (see Level 9).