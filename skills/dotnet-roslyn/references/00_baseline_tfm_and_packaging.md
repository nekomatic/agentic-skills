# 00. Baseline TFM, Extended Rules & NuGet Packaging

Roslyn analyzers, code fixes, diagnostic suppressors, and source generators load
directly inside the C# compiler (`csc`), MSBuild build nodes, Visual Studio
(`devenv`), and IDE language servers. Those hosts run on both `.NET Framework`
and modern `.NET`, so packaging discipline matters as much as code logic.

## Target Framework Matrix

| Project Kind | Required TFM | Notes |
| --- | --- | --- |
| `DiagnosticAnalyzer` / `DiagnosticSuppressor` | `netstandard2.0` | Mandatory for compiler and VS compatibility |
| `IIncrementalGenerator` | `netstandard2.0` | Mandatory for compiler and VS compatibility |
| `CodeFixProvider` / `CodeRefactoringProvider` | `netstandard2.0` | Keep workspace dependencies minimal |
| Unit & verifier test projects | `net8.0` / `net9.0` / `net10.0` | Exclude post-`.NET 10` TFMs |
| Consuming apps & libraries | `net8.0` / `net9.0` / `net10.0` | Reference analyzer as `DevelopmentDependency` |

Use `<LangVersion>latest</LangVersion>` (or a pinned version such as `12.0` or
`13.0`) on the `netstandard2.0` project so you can write modern C# syntax while
emitting a `netstandard2.0`-compatible assembly. Add polyfills (such as
`IsExternalInit` for `record` and `init` properties) as `internal` types when
needed instead of raising the TFM.

## Production `.csproj` Configuration

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.0</TargetFramework>
    <LangVersion>13.0</LangVersion>
    <Nullable>enable</Nullable>
    <IsRoslynComponent>true</IsRoslynComponent>
    <EnforceExtendedAnalyzerRules>true</EnforceExtendedAnalyzerRules>
    <DevelopmentDependency>true</DevelopmentDependency>
    <IncludeBuildOutput>false</IncludeBuildOutput>
    <SuppressDependenciesWhenPacking>true</SuppressDependenciesWhenPacking>
    <NoPackageAnalysis>false</NoPackageAnalysis>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.CSharp" Version="4.11.0" PrivateAssets="all" />
    <PackageReference Include="Microsoft.CodeAnalysis.Analyzers" Version="3.11.0" PrivateAssets="all" />
  </ItemGroup>

  <ItemGroup>
    <None Include="$(OutputPath)\$(AssemblyName).dll"
          Pack="true"
          PackagePath="analyzers/dotnet/cs"
          Visible="false" />
  </ItemGroup>
</Project>
```

### What Each MSBuild Property Does

- **`IsRoslynComponent=true`**: Marks the project for IDE Roslyn component
  debugging (launch profile for testing against a target project) and component
  validation.
- **`EnforceExtendedAnalyzerRules=true`**: Activates strict analyzer and
  generator rules from `Microsoft.CodeAnalysis.Analyzers`, including `RS1035`
  (no banned file/network/environment I/O inside analyzers or generators),
  `RS1036` (missing `EnforceExtendedAnalyzerRules` or analyzer config hygiene),
  and release-tracking checks.
- **`DevelopmentDependency=true`** + **`IncludeBuildOutput=false`**: Stops the
  analyzer DLL from flowing into consumers' `lib/` runtime output or transitive
  dependency graphs.
- **`SuppressDependenciesWhenPacking=true`**: Prevents `Microsoft.CodeAnalysis.*`
  packages from being listed as consumer runtime dependencies inside the
  `.nuspec`.
- **`PackagePath="analyzers/dotnet/cs"`**: Exact NuGet folder the .NET SDK
  scans to load C# analyzers and generators.

## Referencing Analyzers Locally (ProjectReference)

When consuming an analyzer or generator inside the same solution, wire it as an
analyzer artifact so it never ships in `bin/`:

```xml
<ItemGroup>
  <ProjectReference Include="..\MyCompany.Analyzers\MyCompany.Analyzers.csproj"
                    OutputItemType="Analyzer"
                    ReferenceOutputAssembly="false" />
</ItemGroup>
```

## Multi-Roslyn NuGet Packaging

Older Visual Studio and `.NET 8` SDK hosts bundle older Roslyn compiler builds
than `.NET 9` or `.NET 10` SDKs. If your generator needs newer Roslyn APIs
(such as `GetInterceptableLocation` or newer `CSharp13` syntax nodes) while
still serving older hosts, ship versioned analyzer folders inside one package:

```text
analyzers/dotnet/roslyn4.4/cs/MyGen.dll   # Baseline host compatibility
analyzers/dotnet/roslyn4.8/cs/MyGen.dll   # .NET 8 SDK hosts
analyzers/dotnet/roslyn4.11/cs/MyGen.dll  # Newer C# 12/13/14 APIs & perf
```

Share pure DTOs, string builders, and emitters via linked files or a shared
source project, and gate newer syntax APIs cleanly behind preprocessor symbols
(`ROSLYN4_11_OR_GREATER`).

## Extra Runtime Dependencies Trap

The compiler loads analyzer assemblies into an isolated load context with only
`netstandard2.0` and compiler assemblies preloaded. Do **not** depend on
third-party NuGet libraries (for example `Newtonsoft.Json` or `Humanizer`)
inside an analyzer DLL unless you explicitly embed/IL-repack or pack them beside
your analyzer DLL in `analyzers/dotnet/cs/` and resolve assembly conflicts. In
practice, zero-dependency analyzer DLLs are far more reliable and faster.

## Supply-Chain Pinning Baseline

Because analyzers execute during `dotnet build`:

- Pin `Microsoft.CodeAnalysis.CSharp` and every third-party analyzer package in
  Central Package Management (`Directory.Packages.props`).
- Commit `packages.lock.json` (`<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>`).
- Configure NuGet package source mapping in `nuget.config`.
- Never place `Microsoft.CodeAnalysis.CSharp.Workspaces` inside a pure
  build-time analyzer/generator assembly; keep workspace dependencies in a
  separate `.CodeFixes` project.

## Read-Only Inspection of Generated Files

To inspect generated `.g.cs` files without committing them, enable file emission
in `Debug` builds only:

```xml
<PropertyGroup Condition="'$(Configuration)' == 'Debug'">
  <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
  <CompilerGeneratedFilesOutputPath>$(BaseIntermediateOutputPath)Generated</CompilerGeneratedFilesOutputPath>
</PropertyGroup>
```

Keep `obj/` gitignored and never hand-edit generated `.g.cs` output.
