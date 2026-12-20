# MSBuild `.csproj`, CPM, `.slnx` & SDK Tool Management (.NET 8--10)

## Contents

- [1. SDK-Style `.csproj` & `Directory.Build.props`](#1-sdk-style-csproj--directorybuildprops)
- [2. Central Package Management (`Directory.Packages.props`)](#2-central-package-management-directorypackagesprops)
- [3. XML Solutions (`.slnx`) & Reading `.csproj` Safely](#3-xml-solutions-slnx--reading-csproj-safely)
- [4. Local Tool Manifests (`.config/dotnet-tools.json`)](#4-local-tool-manifests-configdotnet-toolsjson)
- [5. Deterministic CI Restore Checklist](#5-deterministic-ci-restore-checklist)

## 1. SDK-Style `.csproj` & `Directory.Build.props`

Keep individual `.csproj` files minimal and centralize shared compiler,
analyzer, and packaging defaults in `Directory.Build.props` at the repo root.
Prefer `dotnet new`, `dotnet sln`, and `dotnet add package` for project
scaffolding so references remain valid and canonical.

```xml
<Project>
  <PropertyGroup>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <AnalysisLevel>latest-recommended</AnalysisLevel>
    <LangVersion>latest</LangVersion>
  </PropertyGroup>
</Project>
```

Use unique project names across a solution to avoid `.slnx` collisions.

## 2. Central Package Management (`Directory.Packages.props`)

Enable CPM at the repository root to eliminate NuGet version drift across
projects and keep every `<PackageReference Include="..."/>` versionless.

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
    <CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="System.CommandLine" Version="2.0.0" />
    <PackageVersion Include="Spectre.Console" Version="0.50.0" />
    <PackageVersion Include="CliWrap" Version="3.8.2" />
    <PackageVersion Include="NCrontab" Version="3.3.3" />
  </ItemGroup>
</Project>
```

Avoid inline `VersionOverride` attributes except for documented short-lived
migrations. Commit `packages.lock.json` when using `<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>`.

## 3. XML Solutions (`.slnx`) & Reading `.csproj` Safely

- Use `.slnx` (`.NET 9/10` SDK): `dotnet new sln -n App --format slnx` produces
  minimal, readable XML diffs compared to legacy GUID-heavy `.sln` files.
- When inspecting `.csproj` files statically (for example in tooling or
  audits), parse XML with DTD processing prohibited (`DtdProcessing.Prohibit`,
  `XmlResolver = null`) to prevent XXE attacks.
- Check `<TargetFramework>` / `<TargetFrameworks>`, `<PackageReference>`,
  `<OutputType>`, `<IsPackable>`, and `<Nullable>` without executing MSBuild
  targets on untrusted repositories.

## 4. Local Tool Manifests (`.config/dotnet-tools.json`)

Prefer local tool manifests over global installs so every developer and CI
runner executes the exact same pinned tool version:

```powershell
dotnet new tool-manifest
dotnet tool install Cake.Tool --version 5.0.0
dotnet tool install GitVersion.Tool --version 6.1.0
dotnet tool restore
```

Global tools (`dotnet tool install -g`) are appropriate only for personal
machine utilities unrelated to repository build determinism.

## 5. Deterministic CI Restore Checklist

- `[+]` Root `global.json` pins the `.NET` SDK band (`8.0` / `9.0` / `10.0`).
- `[+]` Root `Directory.Build.props` centralizes `Nullable`, `AnalysisLevel`, and `TreatWarningsAsErrors`.
- `[+]` Root `Directory.Packages.props` manages all NuGet versions centrally.
- `[+]` `.config/dotnet-tools.json` pins all build/lint CLI tools; CI runs `dotnet tool restore`.
- `[+]` Static `.csproj` readers disable DTDs and external XML resolvers.
