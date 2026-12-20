# 07. Architecture Decisions: Choosing the Right Mechanism

Always pick the **lightest, most transparent mechanism** that satisfies the
requirement with acceptable build-time cost, debugging ergonomics, and Native
AOT compatibility.

## Decision Matrix (.NET 8--10)

| Mechanism | Apply When | Do NOT Apply When | Debuggability | AOT Impact | Maintenance Cost |
| --- | --- | --- | --- | --- | --- |
| `.editorconfig` + SDK `CA*`/`IDE*` | Standard style, perf, crypto, async, nullability rules | Custom org-specific domain rules | High | `[+]` Helps | Very low |
| `BannedApiAnalyzers` (`RS0030`) | Forbidding known APIs org-wide (`DateTime.Now`, `BinaryFormatter`) | Rule needs dataflow or context checks | High | `[+]` Helps | Very low (text file) |
| `PublicApiAnalyzers` (`RS0016`--`RS0037`) | Versioned NuGet packages and external SDKs | Internal apps with no external binary consumers | High | Neutral | Low (PR churn) |
| Custom `IOperation` Analyzer | Semantic/dataflow rules that text bans cannot express | Simple banned symbol or regex check | Medium | `[+]` Helps | Medium |
| `DiagnosticSuppressor` | Narrow, proven third-party false positives | Hiding real security, async, or AOT bugs | Low (hidden) | Risk if abused | Low |
| `IIncrementalGenerator` | Additive zero-reflection codegen (DI, DTOs, mappers, unions, routes) | Rewriting existing method bodies | High (`.g.cs`) | `[+]` Enabler | Medium-High |
| Generator-Emitted `[InterceptsLocation]` | Specialized AOT frameworks redirecting exact call sites | General app code or hand-authored patches | Low-Medium | `[+]` Enabler | High |
| `CSharpSyntaxRewriter` / `DocumentEditor` | IDE code fixes, migrations, semantic transpilers | Simple symbol ban or regex rename | High (source diff) | Neutral | Medium |
| Static-Spec CLI Codegen (`NSwag`) | Committed OpenAPI specs in locked CI | Reflecting untrusted `.dll` files at build time | High (`.g.cs`) | `[ ]` Check JSON | Low-Medium |
| `Fody` IL Weaving (`Mono.Cecil`) | Legacy codebases requiring post-compile body injection | Anything `IIncrementalGenerator` can express | Low (IL only) | `[ ]` Re-verify | Medium |
| Runtime Reflection / `System.Reflection.Emit` | Truly dynamic plugin hosts where types are unknown at compile time | Known compile-time shapes, Native AOT targets | Medium | `[-]` Breaks AOT | Low-Medium |
| Architecture Tests (`ArchUnitNET` / `NDepend`) | Cross-assembly layer/cycle boundaries and complexity trends | Expecting instant editor squiggles before test/build | High | Neutral | Low |

## Escalation Ladder (Start at Step 1)

1. Can an existing SDK `CA*`/`IDE*` rule or `.editorconfig` setting solve it?
2. Can a single line in `BannedSymbols.txt` (`RS0030`) solve it?
3. Can a vetted MIT/Apache-2.0 analyzer (`VSTHRD*`, `MA*`, `RCS*`) solve it?
4. If enforcement still requires custom logic, write a concurrent `IOperation`
   `DiagnosticAnalyzer` (optionally paired with a `BatchFixer` `CodeFixProvider`).
5. If removing runtime reflection or boilerplate, write an additive
   `IIncrementalGenerator` with `ForAttributeWithMetadataName`.
6. Only escalate to generator-emitted `[InterceptsLocation]` when you cannot
   change call-site APIs and AOT performance justifies the added opacity.
7. Only retain `Fody` when existing method bodies *must* be rewritten after
   compilation and migration to source generators is impractical.

## Six Questions Before Writing an ADR

1. What are the exact target TFMs (`net8.0`/`net9.0`/`net10.0`) and is Native
   AOT or trimming required?
2. Who consumes the output -- internal apps only, or external NuGet packages
   requiring `PublicApiAnalyzers` and multi-Roslyn folders?
3. Does the requirement forbid a pattern (analyzer), generate new types
   (generator), transform existing source (rewriter/codemod), or redirect a call
   site (interceptor)?
4. What is the build-time and IDE-typing budget? (Have we defined caching tests
   using `CSharpGeneratorDriver`?)
5. What are the supply-chain, licensing, and fork-PR trust boundaries for any
   new third-party package?
6. How will existing violations be rolled out and reverted (baseline counts,
   warning-before-error phasing, single-commit codemod branch)?

## Anti-Patterns to Reject Explicitly in ADRs

- Using runtime reflection when `IIncrementalGenerator` handles the shape at
  compile time on AOT targets.
- Choosing `Fody` for new MVVM `INotifyPropertyChanged` code instead of source
  generators.
- Choosing legacy `ISourceGenerator` for any new generator.
- Choosing DLL-reflection CLI codegen over static committed OpenAPI specs.
- Adding unvetted analyzer packages without source mapping and lockfiles.
