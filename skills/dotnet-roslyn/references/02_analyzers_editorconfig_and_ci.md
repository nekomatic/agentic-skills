# 02. EditorConfig, GlobalConfig, NDepend & Fody Trade-Offs

## Contents

1. [EditorConfig Hierarchy & Severity Levels](#1-editorconfig-hierarchy--severity-levels)
2. [AnalysisLevel & Build Enforcement](#2-analysislevel--build-enforcement)
3. [Global AnalyzerConfig (`.globalconfig`)](#3-global-analyzerconfig-globalconfig)
4. [Naming Rules (`IDE1006`) & Generated Code](#4-naming-rules-ide1006--generated-code)
5. [NDepend Architectural Metrics & CQLinq](#5-ndepend-architectural-metrics--cqlinq)
6. [Fody IL Weaving vs. Roslyn Source Generators](#6-fody-il-weaving-vs-roslyn-source-generators)

## 1. EditorConfig Hierarchy & Severity Levels

`.editorconfig` configures formatting, `IDE*` code style rules, and `CA*` /
third-party analyzer severities. Roslyn walks upward from each source file to
the filesystem root and merges settings; **closest file wins**. Always put
`root = true` in the repository-root `.editorconfig` so user/machine configs
cannot leak into builds.

```text
repo-root/
  .editorconfig        # Shared baseline (root = true)
  src/.editorconfig    # Strict production overrides
  tests/.editorconfig  # Relaxed rules (e.g., CA1707 underscores in test names)
```

| Severity | Build Output | IDE Squiggle | Fails Build (`TreatWarningsAsErrors`) |
| --- | --- | --- | --- |
| `error` | Error | Red | Always |
| `warning` | Warning | Green | Yes (when enabled) |
| `suggestion` | None | Gray dots | No |
| `silent` | None | None | No (code fix still offered) |
| `none` | None | None | No (fully disabled) |

Bulk category overrides work for `CA*` rules (for example
`dotnet_analyzer_diagnostic.category-Security.severity = error`), but `IDE*`
rules must be configured individually via `dotnet_diagnostic.IDE*.severity`.

Precedence (highest to lowest):

1. Per-rule `.editorconfig` entry (`dotnet_diagnostic.CA1822.severity`)
2. Per-category `.editorconfig` entry (`dotnet_analyzer_diagnostic.category-Performance.severity`)
3. `.globalconfig` with highest `global_level`
4. `.globalconfig` with lower `global_level`
5. SDK default (`AnalysisLevel`)

## 2. AnalysisLevel & Build Enforcement

Configure built-in SDK, AOT, trim, and code-style analyzers centrally in root
`Directory.Build.props`:

```xml
<Project>
  <PropertyGroup>
    <Nullable>enable</Nullable>
    <EnableNETAnalyzers>true</EnableNETAnalyzers>
    <AnalysisLevel>latest-recommended</AnalysisLevel>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
    <EnableAotAnalyzer>true</EnableAotAnalyzer>
    <EnableTrimAnalyzer>true</EnableTrimAnalyzer>
    <TreatWarningsAsErrors Condition="'$(CI)' == 'true'">true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
```

Without `<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>`, `IDE*` rules
run only inside the IDE and silently pass `dotnet build` in CI. Pin
`AnalysisLevel` to a major SDK version (such as `8-recommended` or
`10-recommended`) if you want deterministic rule sets across SDK upgrades.

## 3. Global AnalyzerConfig (`.globalconfig`)

Unlike `.editorconfig`, a `.globalconfig` file has **no directory traversal**
and **no file glob sections**; it applies flatly to an entire compilation. NuGet
analyzer packages ship `.globalconfig` files in `buildTransitive/` with
negative `global_level` values so user overrides always win.

```ini
is_global = true
global_level = 100

dotnet_diagnostic.CA1822.severity = warning
dotnet_diagnostic.CA2016.severity = warning
dotnet_diagnostic.IDE0005.severity = warning
```

Include it explicitly via `<GlobalAnalyzerConfigFiles>` in `Directory.Build.props`:

```xml
<ItemGroup>
  <GlobalAnalyzerConfigFiles Include="$(MSBuildThisFileDirectory).globalconfig" />
</ItemGroup>
```

## 4. Naming Rules (`IDE1006`) & Generated Code

Define naming groups, styles, and bindings in `.editorconfig`:

```ini
[*.cs]
dotnet_naming_symbols.interfaces.applicable_kinds = interface
dotnet_naming_style.interface_prefix.capitalization = pascal_case
dotnet_naming_style.interface_prefix.required_prefix = I
dotnet_naming_rule.interfaces_must_start_with_i.symbols = interfaces
dotnet_naming_rule.interfaces_must_start_with_i.style = interface_prefix
dotnet_naming_rule.interfaces_must_start_with_i.severity = warning

[*.g.cs]
generated_code = true

[*.generated.cs]
generated_code = true
```

Marking generated globs with `generated_code = true` ensures analyzers calling
`ConfigureGeneratedCodeAnalysis(None)` skip them consistently.

## 5. NDepend Architectural Metrics & CQLinq

NDepend (commercial license required) analyzes **compiled IL assemblies**
post-build rather than C# source inside the compiler. Use it alongside Roslyn
when you need solution-wide dependency graphs, trend baselines, and technical
debt tracking.

| Metric | Healthy Range | Warning | Critical | Meaning |
| --- | --- | --- | --- | --- |
| Cyclomatic Complexity | 1--10 | 11--20 | >20 | Independent execution paths per method |
| Method LOC | 1--20 | 21--40 | >40 | Executable lines per method |
| Afferent/Efferent Coupling (Ca/Ce) | -- | >20 | >50 | Incoming / outgoing type dependencies |
| Instability (`Ce / (Ca + Ce)`) | 0.0--1.0 | ~0.5 | -- | 0 = stable, 1 = unstable |

Example CQLinq quality gate (always exclude compiler-generated code with
`!m.IsGeneratedByCompiler`):

```csharp
failif count > 0
from m in Methods
where m.CyclomaticComplexity > 30
   && !m.IsGeneratedByCompiler
select new { m, m.CyclomaticComplexity }
```

Use baseline comparisons (`m.WasAdded()`, `m.OlderVersion()`) in CI to stop new
regressions without rewriting legacy code in one PR. For MIT/Apache-2.0
in-process layer tests without commercial licensing, pair Roslyn with
architecture test libraries (`ArchUnitNET` / `NetArchTest`).

## 6. Fody IL Weaving vs. Roslyn Source Generators

Fody (`FodyWeavers.xml`, `BaseModuleWeaver` via `Mono.Cecil`) mutates compiled
IL **after** `csc` finishes. Common add-ins include `PropertyChanged.Fody`,
`NullGuard.Fody`, `MethodTimer.Fody`, and `ConfigureAwait.Fody`.

| Criterion | Roslyn Source Generator | Fody IL Weaver |
| --- | --- | --- |
| Output inspectability | Readable `.g.cs` source | Mutated IL (requires ILSpy / `dotnet-ilverify`) |
| Debugging experience | Step straight into emitted C# | Invisible to source debugger unless PDBs rewritten |
| Capabilities | Strictly additive (`partial` types) | Can rewrite existing method bodies in place |
| AOT / build-time impact | Incremental caching per file | Re-scans and rewrites entire assembly each build |

Prefer `IIncrementalGenerator` for every additive task (MVVM boilerplate via
`CommunityToolkit.Mvvm`, serialization, DI, mapping). Reserve Fody strictly for
existing codebases that depend on post-compile method-body injection, commit
`FodyWeavers.xml` and `FodyWeavers.xsd`, pin versions in CPM, verify order of
weavers (for example `NullGuard` before `MethodTimer`), and inspect woven output
with `dotnet-ilverify`.
