# Roslyn, Codegen & Build Supply-Chain Audit Rubric (`.NET 8--10`)

Distilled from cross-source engineering best practices and official documentation.

## Contents

- [1. Roslyn Analyzers, API Restrictions & Licensing](#1-roslyn-analyzers-api-restrictions--licensing)
- [2. Incremental Generators, Interceptors & Transpilers](#2-incremental-generators-interceptors--transpilers)
- [3. Conditional Boundary Checks](#3-conditional-boundary-checks)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. Roslyn Analyzers, API Restrictions & Licensing

| Rule ID | Severity | Hazard Pattern | Pass 2 Verification | Recommended Replacement |
| --- | --- | --- | --- | --- |
| `ROS-REV-01` | `CONCERNS` | `RegisterSyntaxNodeAction` matching `node.ToString() == "DateTime.Now"`, omitting `EnableConcurrentExecution`, or omitting `GeneratedCodeAnalysisFlags.None` | Check `Initialize(AnalysisContext)` body | `RegisterCompilationStartAction` + `IOperation` + `SymbolEqualityComparer.Default` + concurrent execution |
| `ROS-REV-02` | `BLOCK` | Unvetted third-party analyzer/generator NuGet packages, or MSBuild targets running `NSwag` `.dll` reflection on fork PRs with CI secrets | Inspect `nuget.config`, CPM `Directory.Packages.props`, CI workflows, and `.csproj` `<Exec>` targets | Package source mapping + lockfiles + isolated unprivileged CI runner + generate from static OpenAPI/proto |
| `ROS-REV-03` | `CONCERNS` | Pointing at archived `dotnet/roslyn-analyzers` or adopting `SonarAnalyzer.CSharp` without legal review of `LGPL-3.0` / `SSALv1` terms | Check exact package IDs and versions in `.csproj` / `Directory.Packages.props` | SDK-bundled `NetAnalyzers`, `BannedApiAnalyzers`/`PublicApiAnalyzers`, MIT/Apache-2.0 (`Meziantou.Analyzer`, `vs-threading`, `ArchUnitNET`) |
| `ROS-REV-04` | `BLOCK` | Repo-wide `<NoWarn>$(NoWarn);IL2026;IL3050;VSTHRD002;CA5350</NoWarn>` in `Directory.Build.props` | Confirm suppression is NOT scoped to a single justified generated/interop file | Remove global `<NoWarn>`, fix root cause, or use narrow `[UnconditionalSuppressMessage]` with justification |

## 2. Incremental Generators, Interceptors & Transpilers

| Rule ID | Severity | Hazard Pattern | Pass 2 Verification | Recommended Replacement |
| --- | --- | --- | --- | --- |
| `ROS-REV-05` | `CONCERNS` | Returning raw `SyntaxNode` / `ISymbol` / `Compilation` from `ForAttributeWithMetadataName` / `CreateSyntaxProvider` | Trace exact return type of `transform` lambda | Project immediately into immutable `record` with value-equatable `EquatableArray<T>` fields |
| `ROS-REV-06` | `BLOCK` | Hand-authored `[InterceptsLocation(filePath, line, column)]` pasted inside application code | Verify file is NOT inside `obj/` or generator emitter template | Restrict `[InterceptsLocation]` strictly to `IIncrementalGenerator` output |
| `ROS-REV-07` | `CONCERNS` | New `.NET 8--10` generators implementing legacy `ISourceGenerator`, or transpilers transforming C# to HLSL/TS/SQL via regex chains | Check interface declaration and transpiler strategy | Migrate to `IIncrementalGenerator` and semantic Roslyn `CSharpSyntaxRewriter` |

### Minimal Bad -> Good Diff (Original `.NET 8--10` Incremental Generator Model)

```diff
- var nodes = ctx.SyntaxProvider.ForAttributeWithMetadataName("My.Attr",
-     predicate: static (n, _) => n is TypeDeclarationSyntax,
-     transform: static (c, _) => (TypeDeclarationSyntax)c.TargetNode); // pins Compilation!
+ var models = ctx.SyntaxProvider.ForAttributeWithMetadataName("My.Attr",
+     predicate: static (n, _) => n is TypeDeclarationSyntax,
+     transform: static (c, _) => new TypeModel(
+         c.TargetSymbol.ContainingNamespace.ToDisplayString(),
+         c.TargetSymbol.Name)); // value-equatable record!
```

## 3. Conditional Boundary Checks

- **Generated Interceptors**: Acceptable `[+]` in specialized AOT frameworks (`Dapper.AOT`, RDG, `.NET 10` `AddValidation`); flag `BLOCK` for ad-hoc app patching.
- **`NSwag` Build Targets**: Flag `BLOCK` if reflecting untrusted compiled `.dll`s; acceptable `[+]` when generating from static committed OpenAPI/JSON specs in locked CI.
- **`PublicApiAnalyzers`**: Flag `INFO` if enabled on tiny internal prototypes with zero external binary consumers.
- **Fody IL Weaving**: Acceptable only for audited compile-time weaving in non-AOT targets; flag `CONCERNS` when combined with `<PublishAot>true</PublishAot>` without trim validation.

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm NO `dotnet build` / generator execution was run during review.
- `[ ]` Confirm `transform` really caches a `SyntaxNode`/`ISymbol` instead of extracting strings/bools before filing.
- `[ ]` Confirm `NoWarn` does NOT only silence harmless stylistic `IDE*` rules before filing.
- `[ ]` Check if `NSwag` runs from a committed `.json`/`.yaml` file rather than a compiled `.dll` before filing.
