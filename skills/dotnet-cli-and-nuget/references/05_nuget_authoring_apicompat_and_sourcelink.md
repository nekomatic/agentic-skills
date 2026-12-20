# NuGet Authoring, `ApiCompat`, `SourceLink` & Supply Chain (.NET 8--10)

## Contents

- [1. Multi-Targeting & Strict Compiler Baseline](#1-multi-targeting--strict-compiler-baseline)
- [2. `PublicApiAnalyzers` & `EnablePackageValidation`](#2-publicapianalyzers--enablepackagevalidation)
- [3. `SourceLink`, Deterministic Builds & `.snupkg`](#3-sourcelink-deterministic-builds--snupkg)
- [4. `PolySharp`, Trimming & Native AOT Readiness](#4-polysharp-trimming--native-aot-readiness)
- [5. SemVer, `InternalsVisibleTo` & OIDC Publishing](#5-semver-internalsvisibleto--oidc-publishing)
- [6. Anti-Patterns Checklist](#6-anti-patterns-checklist)

## 1. Multi-Targeting & Strict Compiler Baseline

Target `net8.0;net9.0;net10.0` for runtime libraries (`netstandard2.0` for
Roslyn analyzers, source generators, and MSBuild tasks). Pin a GA C# language
version (`12.0`, `13.0`, `14.0`, or `latest`) -- **never** ship
`<LangVersion>preview</LangVersion>` in published packages.

- Enable `<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`,
  `<AnalysisLevel>latest-recommended</AnalysisLevel>`, and `<Features>strict</Features>`.
- Strictly separate `public` tracked SDK contracts from `internal sealed`
  implementation classes.

## 2. `PublicApiAnalyzers` & `EnablePackageValidation`

- Add `Microsoft.CodeAnalysis.PublicApiAnalyzers` with `PublicAPI.Shipped.txt`
  and `PublicAPI.Unshipped.txt` so accidental public-surface changes trigger
  `RS0016` / `RS0017` at compile time.
- Enable `<EnablePackageValidation>true</EnablePackageValidation>` with
  `<PackageValidationBaselineVersion>` so `ApiCompat` catches binary breaking
  changes across releases and target frameworks.

## 3. `SourceLink`, Deterministic Builds & `.snupkg`

Configure reproducible builds and portable symbols for seamless debugging:

```xml
<PropertyGroup>
  <Deterministic>true</Deterministic>
  <ContinuousIntegrationBuild Condition="'$(CI)' == 'true'">true</ContinuousIntegrationBuild>
  <PublishRepositoryUrl>true</PublishRepositoryUrl>
  <EmbedUntrackedSources>true</EmbedUntrackedSources>
  <IncludeSymbols>true</IncludeSymbols>
  <SymbolPackageFormat>snupkg</SymbolPackageFormat>
  <PublishWindowsPdb>false</PublishWindowsPdb>
</PropertyGroup>
```

Pair with `Microsoft.SourceLink.GitHub` (or matching host package) and include
complete SPDX `<PackageLicenseExpression>`, `<PackageReadmeFile>`, and icon
metadata. Note: `dotnet/roslyn-analyzers` is archived; use built-in .NET SDK
`NetAnalyzers` and current standalone packages.

## 4. `PolySharp`, Trimming & Native AOT Readiness

- Use `PolySharp` (MIT) when downlevel targets need modern C# attributes/types
  (`SetsRequiredMembers`, `CallerArgumentExpression`), keeping generated
  polyfills strictly **`internal`** (avoids `CS0433` diamond collisions).
- Enable `<IsTrimmable>true</IsTrimmable>`, `<IsAotCompatible>true</IsAotCompatible>`,
  and `<EnableTrimAnalyzer>true</EnableTrimAnalyzer>` on runtime libraries; fix
  `IL2026` / `IL3050` at the source instead of hiding them with `<NoWarn>`.

## 5. SemVer, `InternalsVisibleTo` & OIDC Publishing

- Follow SemVer `MAJOR.MINOR.PATCH` strictly with `ApiCompat` enforcement.
- Scope `<InternalsVisibleTo>` strictly to unit-test assemblies, never to
  production consumers.
- Use **NuGet OIDC Trusted Publishing** (short-lived workload identity tokens)
  in CI pipelines rather than storing long-lived static NuGet API keys.

## 6. Anti-Patterns Checklist

- `[-]` `<LangVersion>preview</LangVersion>` in shipped library `.csproj` or `.props`.
- `[-]` Static long-lived `NUGET_API_KEY` secrets in CI YAML.
- `[-]` Broad `<NoWarn>` hiding `IL2026`, `RS0016`, `RS0017`, or `NU5128` on `lib/` packages.
- `[-]` Emitting `public` `PolySharp` polyfills.
- `[+]` `EnablePackageValidation=true`, `IsTrimmable=true`, `IsAotCompatible=true`.
- `[+]` `Deterministic=true`, `PublishWindowsPdb=false`, `.snupkg`, `SourceLink`.
