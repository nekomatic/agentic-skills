# 04. `.slnx` Solutions, CPM, `.NET 10` File-Based Apps & NuGet Trusted Publishing

Modern `.NET 9 / 10` repository hygiene eliminates GUID merge conflicts,
transitive version drift, throwaway `.csproj` boilerplate, and long-lived NuGet
API keys in CI.

## 1. `.slnx` XML Solution Format (`.NET 9 SDK / .NET 10`)

`.slnx` replaces verbose GUID-heavy `.sln` files with minimal, readable XML
that diffs cleanly in pull requests:

```xml
<Solution>
  <Folder Name="/src/">
    <Project Path="src/Orders.Api/Orders.Api.csproj" />
    <Project Path="src/Orders.Worker/Orders.Worker.csproj" />
  </Folder>
  <Folder Name="/tests/">
    <Project Path="tests/Orders.Tests/Orders.Tests.csproj" />
  </Folder>
</Solution>
```

Keep only one solution format active per repo after migrating (`dotnet sln migrate`)
so CI and IDEs do not drift apart.

## 2. Central Package Management (`Directory.Packages.props`)

Pin every NuGet dependency version in one root file and keep `.csproj` files
version-free:

```xml
<!-- Directory.Packages.props -->
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
    <CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="Serilog.AspNetCore" Version="9.0.0" />
    <PackageVersion Include="TUnit" Version="0.19.0" />
  </ItemGroup>
</Project>
```

Pair with `nuget.config` `<packageSourceMapping>` and `packages.lock.json`
(`RestorePackagesWithLockFile=true`) for reproducible, supply-chain-hardened
restores.

## 3. `.NET 10` File-Based C# Apps (`#:package`)

`.NET 10` supports single-file executable scripts via `dotnet run tool.cs`
without creating a `.csproj` directory:

```csharp
#:sdk Microsoft .NET.Sdk
#:package System.CommandLine@2.0.0-beta5.25306.1
#:property TargetFramework=net10.0

Console.WriteLine($"Args count: {args.Length}");
```

Use file-based apps for small dev tools, smoke scripts, and repro harnesses;
promote to a full `.csproj` once the tool needs unit tests, multiple files, or
shared libraries.

## 4. NuGet Trusted Publishing (OIDC)

Replace long-lived static `NUGET_API_KEY` CI secrets with short-lived OIDC
trusted publishing configured directly between GitHub Actions / Azure DevOps
and `nuget.org`:

- Eliminates static key rotation toil and leaked-token supply-chain blasts.
- Restrict publish jobs to protected environments / signed release tags only.
- Combine with `SourceLink`, deterministic builds (`ContinuousIntegrationBuild=true`),
 and `PublicApiAnalyzers` (`RS0016`--`RS0037`).

## Verification Checklist

- `[ ]` Repo uses a single `.slnx` (or legacy `.sln` if pre-.NET 9 tooling requires it).
- `[ ]` `ManagePackageVersionsCentrally` is enabled; zero stray inline `Version="..."` in `.csproj`.
- `[ ]` `packageSourceMapping` + lockfiles enabled for reproducible restores.
- `[ ]` File-based `.cs` apps pin explicit package versions (`#:package Name@ExactVersion`).
- `[ ]` CI package pushes use OIDC trusted publishing, not long-lived static API keys.
