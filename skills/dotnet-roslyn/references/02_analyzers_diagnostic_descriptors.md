# 02. DiagnosticAnalyzer, Descriptors, Release Tracking & Suppressors

A well-behaved `DiagnosticAnalyzer` communicates clearly, respects IDE
responsiveness, tracks its diagnostic IDs over time, and supports clean user
configuration through `.editorconfig`.

## `DiagnosticDescriptor` Anatomy

```csharp
private static readonly DiagnosticDescriptor Rule = new(
    id: "MY0001",
    title: "Avoid DateTime.Now",
    messageFormat: "Use injected TimeProvider instead of '{0}'",
    category: "Reliability",
    defaultSeverity: DiagnosticSeverity.Warning,
    isEnabledByDefault: true,
    description: "Direct wall-clock reads prevent deterministic testing and vary with local time zones.",
    helpLinkUri: "https://example.invalid/rules/MY0001");
```

### Descriptor Hygiene Rules

- **Unique prefix**: Pick a short, organization-owned uppercase prefix (for
  example `MY0001` or `ACME1001`). Avoid colliding with `CS`, `CA`, `IDE`, `RS`,
  `IL`, `MA`, `VSTHRD`, or `RCS`.
- **Single-line concise `title`**, actionable `messageFormat` explaining *what
  to use instead*, and stable `category` (for example `Design`, `Performance`,
  `Reliability`, `Security`, `Usage`).
- **Localization**: For public analyzer packages, pass `LocalizableResourceString`
  backed by `.resx` files instead of hard-coded strings (`RS2000`/`RS1032`).
- **Default severity**: Ship new rules as `DiagnosticSeverity.Warning` or `Info`
  so teams can ratchet to `error` via `.editorconfig` without breaking upgrades.

## Analyzer Release Tracking (`RS2000`--`RS2008`)

When `EnforceExtendedAnalyzerRules=true` is enabled on a Roslyn analyzer
project, `Microsoft.CodeAnalysis.Analyzers` expects two plain-text files in the
project root to track shipped diagnostic IDs across releases (similar to
`PublicAPI.*.txt`):

- `AnalyzerReleases.Shipped.md` -- immutable table of released rule IDs.
- `AnalyzerReleases.Unshipped.md` -- rules added or removed since last release.

```markdown
; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
MY0001 | Reliability | Warning | BanDateTimeNowAnalyzer
```

Include both files as `<AdditionalFiles>` inside the analyzer `.csproj`. On
release cut, move rows from `Unshipped` to `Shipped` under a `## Release 1.0`
heading. Never delete a shipped rule ID silently; record removed rules under
`### Removed Rules`.

## Common Meta-Analyzer Diagnostics (`RS10xx`)

| ID | Meaning | Fix |
| --- | --- | --- |
| `RS1024` | Comparing symbols without `SymbolEqualityComparer` | Use `SymbolEqualityComparer.Default.Equals(a, b)` |
| `RS1025` | Missing `ConfigureGeneratedCodeAnalysis` call | Call `context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None)` |
| `RS1026` | Missing `EnableConcurrentExecution` call | Call `context.EnableConcurrentExecution()` |
| `RS1035` | Banned I/O or environment API inside analyzer/generator | Pass inputs via `AdditionalFiles` or `AnalyzerConfigOptionsProvider` |
| `RS1036` | Missing `EnforceExtendedAnalyzerRules` property | Set `<EnforceExtendedAnalyzerRules>true</EnforceExtendedAnalyzerRules>` |
| `RS1038` | Compiler extensions must target `netstandard2.0` | Set `<TargetFramework>netstandard2.0</TargetFramework>` |

## Narrow `DiagnosticSuppressor`

Use a `DiagnosticSuppressor` only when a third-party analyzer produces a
**proven, repeatable false positive** that cannot be fixed by restructuring app
code or setting an attribute. Prefer suppressing a specific symbol pattern over
adding broad `#pragma` blocks or global `<NoWarn>` entries.

```csharp
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class KnownFrameworkRootSuppressor : DiagnosticSuppressor
{
    private static readonly SuppressionDescriptor Rule = new(
        id: "MYSUP001",
        suppressedDiagnosticId: "CA1812",
        justification: "Instantiated by generated dependency-injection metadata.");

    public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions => [Rule];

    public override void ReportSuppressions(SuppressionAnalysisContext context)
    {
        foreach (var diagnostic in context.ReportedDiagnostics)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (IsVerifiedGeneratedRoot(diagnostic, context))
            {
                context.ReportSuppression(Suppression.Create(Rule, diagnostic));
            }
        }
    }

    private static bool IsVerifiedGeneratedRoot(
        Diagnostic diagnostic,
        SuppressionAnalysisContext context)
    {
        // Restrict strictly to types decorated with the exact framework marker attribute.
        _ = diagnostic;
        _ = context;
        return false;
    }
}
```

### Suppressor Guardrails

- Never suppress security (`CA5xxx`, `CA2100`), AOT/trim (`IL2026`, `IL3050`), or
  deadlock (`VSTHRD002`, `VSTHRD100`) diagnostics with a suppressor.
- Keep predicates narrow and unit-tested with both positive (suppressed) and
  negative (still reported) cases.
- Note that `DiagnosticSuppressor` only runs for diagnostics emitted in the same
  compilation; it cannot hide compiler syntax/binding errors (`CS*`).

## Generated Code Handling

Calling `context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None)`
skips files matching `*.g.cs`, `*.generated.cs`, `// <auto-generated/>` headers,
and `.editorconfig` `generated_code = true` entries. Only opt into
`GeneratedCodeAnalysisFlags.Analyze` when writing a dedicated generator-output
auditor.
