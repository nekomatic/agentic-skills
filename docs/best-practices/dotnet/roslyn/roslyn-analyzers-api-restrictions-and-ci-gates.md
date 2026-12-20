# Roslyn Analyzers, API Restrictions & CI Quality Gates

- **Domain**: `roslyn-and-metaprogramming`
- **Target Scope**: `.NET 8`, `.NET 9`, `.NET 10` (strictly `<= .NET 10`; analyzers target `netstandard2.0`)
- **Side**: Build-Time Tooling / CI Governance / Test-Time Architecture Gate
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md)
- **Primary Evidence**: `INV-007/02`, `INV-003/03`, `INV-007/01`

## 1. Context & When to Apply

Apply these practices whenever you maintain production C# libraries, ASP.NET
Core services, or multi-team solutions targeting `.NET 8`--`.NET 10` that need
deterministic, zero-runtime-cost enforcement of security, concurrency, Native
AOT, API-stability, and Clean Architecture invariants. Roslyn analyzers execute
during compilation (`dotnet build` / IDE), catching defects before code review
rather than after production incidents.

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Practice / Pattern | Primary Pillars Driving Rating | Evidence |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Author custom analyzers with `IOperation`, `EnableConcurrentExecution()`, and `RegisterCompilationStartAction` | Performance, Correctness, Maintainability | `INV-007/02` P01 (`Meziantou.Analyzer`, `vs-threading`) |
| `BP-02` | `[+]` | Restrict dangerous APIs org-wide via `BannedApiAnalyzers` (`RS0030` + `BannedSymbols.txt`) | Security, Correctness, Maintainability | `INV-007/02` P02 (`dotnet/roslyn`) |
| `BP-03` | `[+]` | Enforce async/threading safety (`VSTHRD002`, `VSTHRD100`, `VSTHRD110`) and `CancellationToken` forwarding (`MA0040`) | Correctness, Performance, Security | `INV-007/02` P04, P05 (`vs-threading`, `Meziantou.Analyzer`) |
| `BP-04` | `[+]` | Centralize SDK/AOT/ASP.NET Core analyzers in `Directory.Build.props` + `.editorconfig` | Maintainability, Security, Ops/Cost | `INV-007/02` P08, P09; `INV-003/03` |
| `BP-05` | `[+]` | Guard ReDoS (`MA0009`), culture-safe string comparisons (`MA0074`), and architecture boundaries (`ArchUnitNET`) | Security, Correctness, Maintainability | `INV-007/02` P06, P07 |
| `CP-01` | `[ ]` | `PublicApiAnalyzers` (`RS0016`--`RS0037`) for shipped NuGet/shared contract packages | Maintainability, Ops/Cost | `INV-007/02` P03 |
| `CP-02` | `[ ]` | `DiagnosticSuppressor` for narrow third-party false positives | Maintainability, Security | `INV-007/03` P09 |
| `AP-01` | `[-]` | Relying on `SyntaxNode` string matching and serial analyzer execution | Performance, Correctness | `INV-007/02` P01 |
| `AP-02` | `[-]` | Installing untrusted community analyzer packages without supply-chain review | Security, Ops/Licensing | `INV-007/04` build-time execution risk |
| `AP-03` | `[-]` | Referencing archived `dotnet/roslyn-analyzers` or ignoring `LGPL`/SSAL analyzer licenses | Ops/Licensing, Maintainability | `INV-007/02` Scope (`archive` stub, `SonarAnalyzer.CSharp`) |
| `AP-04` | `[-]` | Broad `#pragma warning disable` / `<NoWarn>` silencing `IL2026`/`IL3050`/`VSTHRD` globally | Security, Correctness, AOT | `INV-007/02` P04, P09; `INV-003/03` |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `[+]` BP-01: Write Custom Analyzers Using `IOperation` & Compilation-Start Caching
- **Why Best Practice**:
  - *Correctness/Concurrency*: `IOperation` abstracts syntax sugar (target-typed `new()`, aliases, extension calls), eliminating missed edge cases. `EnableConcurrentExecution()` validates thread-safety by design.
  - *Security*: Deterministic AST/semantic rules run read-only inside the compiler without executing target code.
  - *Performance/Memory*: Resolving `INamedTypeSymbol` once inside `RegisterCompilationStartAction` and skipping generated code (`GeneratedCodeAnalysisFlags.None`) keeps IDE typing latency low.
  - *Maintainability/AOT*: Analyzer assemblies target `netstandard2.0` cleanly with zero runtime footprint in the shipped app.
  - *Ops/Licensing/Cost*: Build-time checks eliminate expensive manual review loops and late QA bugs.
- **Why Not Alternatives**: Pure `RegisterSyntaxNodeAction` misses type identity (`Regex` vs. `MyApp.Regex`) and breaks on implicit syntax forms; regex/grep linters produce high false positives and ignore semantics.

```csharp
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BanLegacyApiAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        "MY0001", "Avoid legacy API", "Do not call '{0}'.", "Usage",
        DiagnosticSeverity.Error, isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var targetType = start.Compilation.GetTypeByMetadataName("System.DateTime");
            if (targetType is null) return;
            start.RegisterOperationAction(opCtx =>
            {
                var prop = (IPropertyReferenceOperation)opCtx.Operation;
                if (SymbolEqualityComparer.Default.Equals(prop.Property.ContainingType, targetType) &&
                    prop.Property.Name == "Now")
                    opCtx.ReportDiagnostic(Diagnostic.Create(Rule, prop.Syntax.GetLocation(), "DateTime.Now"));
            }, OperationKind.PropertyReference);
        });
    }
}
```

### `[+]` BP-02: Enforce Org-Wide API Restrictions via `BannedApiAnalyzers` (`RS0030`)
- **Why Best Practice**:
  - *Correctness/Concurrency*: Blocks nondeterministic APIs (`DateTime.Now`, `Task.Result`) consistently across every project in the solution.
  - *Security*: Immediately forbids `FromSqlRaw`, `BinaryFormatter`, `Activator.CreateInstance`, or unapproved HTTP/crypto APIs at build time.
  - *Performance/Memory*: Runs natively inside Roslyn with negligible overhead compared to authoring custom C# analyzers for simple bans.
  - *Maintainability/AOT*: Plain-text `BannedSymbols.txt` needs zero analyzer project maintenance and doubles as executable documentation for AOT bans (`Type.GetType`).
  - *Ops/Licensing/Cost*: MIT-licensed via `dotnet/roslyn` (`Microsoft.CodeAnalysis.BannedApiAnalyzers`).
- **Why Not Alternatives**: Code review checklists decay as teams grow; custom analyzers duplicate what `BannedSymbols.txt` expresses in one line per symbol.

```text
# BannedSymbols.txt (included via <AdditionalFiles Include="BannedSymbols.txt" />)
P:System.DateTime.Now;Use TimeProvider.GetUtcNow() for deterministic, testable time.
M:System.Type.GetType(System.String);Breaks Native AOT trimming; use static dispatch or source generation.
P:System.Threading.Tasks.Task`1.Result;Use await to avoid thread-pool starvation (VSTHRD002).
```

### `[+]` BP-03: Enforce Async Safety (`VSTHRD`) & `CancellationToken` Forwarding (`MA0040`)
- **Why Best Practice**:
  - *Correctness/Concurrency*: `VSTHRD002` blocks sync-over-async deadlocks; `VSTHRD100` bans uncatchable `async void` crashes; `VSTHRD110` catches dropped `Task` failures.
  - *Security*: `MA0040` ensures client-disconnect/timeout tokens propagate down to DB and HTTP calls, blunting slow-loris/amplification DoS.
  - *Performance/Memory*: Eliminates thread-pool starvation under bursty ASP.NET Core traffic.
  - *Maintainability/AOT*: Zero runtime overhead and works cleanly with Native AOT.
  - *Ops/Licensing/Cost*: Both `Microsoft.VisualStudio.Threading.Analyzers` and `Meziantou.Analyzer` are MIT-licensed and actively maintained.
- **Why Not Alternatives**: Manual profiling or load testing only catches thread starvation after regressions merge; runtime timeouts cannot cancel orphaned I/O without token propagation.

```csharp
public async Task<OrderSummary?> GetSummaryAsync(
    Guid orderId, HttpClient client, CancellationToken cancellationToken)
{
    using var response = await client
        .GetAsync($"/api/orders/{orderId}", cancellationToken)
        .ConfigureAwait(false);
    return response.IsSuccessStatusCode
        ? await response.Content.ReadFromJsonAsync<OrderSummary>(cancellationToken).ConfigureAwait(false)
        : null;
}
```

### `[+]` BP-04: Centralize SDK, ASP.NET Core & AOT Analyzers in `Directory.Build.props`
- **Why Best Practice**:
  - *Correctness/Concurrency*: Applies uniform `AnalysisLevel`, `EnforceCodeStyleInBuild`, and `TreatWarningsAsErrors` (in CI) across every `.csproj` automatically.
  - *Security*: Activates `CA5xxx` crypto/security analyzers and ASP.NET Core rules (`ASP0000`--`ASP0028`, e.g., `ASP0028` `ListenAnyIP`).
  - *Performance/Memory*: Enables `EnableAotAnalyzer` and `EnableTrimAnalyzer` (`IL2026`, `IL3050`, `IL2070`) early before publish time.
  - *Maintainability/AOT*: Single source of truth eliminates per-project drift; pairs seamlessly with Central Package Management.
  - *Ops/Licensing/Cost*: Built directly into the MIT-licensed .NET 8/9/10 SDK -- zero extra packages required.
- **Why Not Alternatives**: Per-project `.csproj` properties inevitably drift; running analyzers only at `dotnet publish -p:PublishAot=true` discovers AOT breaks far too late.

```xml
<Project>
  <PropertyGroup>
    <AnalysisLevel>latest-recommended</AnalysisLevel>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
    <EnableAotAnalyzer>true</EnableAotAnalyzer>
    <EnableTrimAnalyzer>true</EnableTrimAnalyzer>
    <TreatWarningsAsErrors Condition="'$(CI)' == 'true'">true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
```

### `[+]` BP-05: Pair String/Regex Analyzers (`MA0009`/`MA0074`) with Architecture Tests (`ArchUnitNET`)
- **Why Best Practice**:
  - *Correctness/Concurrency*: `MA0074` stops locale-dependent bugs (e.g., Turkish `i`/`I` case mismatch) by requiring explicit `StringComparison`.
  - *Security*: `MA0009` enforces explicit timeouts or `RegexOptions.NonBacktracking`, neutralizing ReDoS.
  - *Performance/Memory*: Encourages `StringComparison.Ordinal` and `[GeneratedRegex]` span paths.
  - *Maintainability/AOT*: `ArchUnitNET` enforces Clean Architecture/SOLID layering across compiled assemblies independently of project-reference hacks.
  - *Ops/Licensing/Cost*: `Meziantou.Analyzer` (MIT) + `ArchUnitNET` (Apache-2.0) run cleanly in standard CI pipelines.
- **Why Not Alternatives**: Project references alone cannot forbid reverse namespaces or leaky DTOs inside a single assembly; `MA0074` catches runtime culture bugs that US-English CI machines never trigger.

```csharp
using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

public sealed class ArchitectureTests
{
    private static readonly Architecture Arch = new ArchLoader()
        .LoadAssemblies(typeof(DomainMarker).Assembly, typeof(InfraMarker).Assembly)
        .Build();

    [Fact]
    public void Domain_Must_Not_Depend_On_Infrastructure() =>
        Types().That().ResideInNamespace("MyApp.Domain")
            .Should().NotDependOnAnyTypesThat().ResideInNamespace("MyApp.Infrastructure")
            .Check(Arch);
}
```

### `[ ]` CP-01: `PublicApiAnalyzers` (`RS0016`--`RS0037`)
- **Apply Only When**: Shipping NuGet packages, shared enterprise SDKs, or versioned binary contracts consumed by external repositories.
- **Do NOT Apply When**: Building internal deployable microservices, vertical-slice web apps, or fast-moving private prototypes with no external binary consumers.
- **Why Conditional**:
  - *Correctness & Maintainability*: Guarantees zero accidental breaking signature changes via tracked `PublicAPI.Shipped.txt` / `PublicAPI.Unshipped.txt`.
  - *Performance/Ops/Cost*: Adds strict merge-conflict churn on internal apps where the compiler already validates all callers together inside one solution.

```text
# PublicAPI.Unshipped.txt (tracked for external library contracts only)
#nullable enable
MySdk.Client.OrderClient.GetOrderAsync(System.Guid, System.Threading.CancellationToken) -> System.Threading.Tasks.Task<MySdk.Contracts.OrderDto?>
```

### `[ ]` CP-02: `DiagnosticSuppressor` for Narrow Third-Party False Positives
- **Apply Only When**: A specific analyzer or compiler rule emits provably incorrect warnings on valid framework-generated or library-mandated patterns that cannot be refactored.
- **Do NOT Apply When**: Suppressing warnings to skip fixing real security, concurrency, or AOT defects, or hiding repo-wide categories.
- **Why Conditional**:
  - *Security & Correctness*: Can silently mask genuine bugs if suppression predicates are overly broad.
  - *Maintainability*: Documents justification centrally in code rather than scattering `#pragma warning disable` comments across dozens of files.

```csharp
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NarrowFalsePositiveSuppressor : DiagnosticSuppressor
{
    private static readonly SuppressionDescriptor Descriptor = new(
        "MYSUP001", "CA1812", "Instantiated via DI activator metadata in generated host.");

    public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions => [Descriptor];

    public override void ReportSuppressions(SuppressionAnalysisContext context)
    {
        foreach (var diag in context.ReportedDiagnostics)
            if (IsKnownDiRootType(diag, context))
                context.ReportSuppression(Suppression.Create(Descriptor, diag));
    }

    private static bool IsKnownDiRootType(Diagnostic diag, SuppressionAnalysisContext ctx) => false;
}
```

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `[-]` AP-01: Syntax-Only Analyzer Matching Without Semantic Verification or Concurrency
- **What It Looks Like**: Using `RegisterSyntaxNodeAction` to compare identifier text (`node.ToString() == "DateTime.Now"`), omitting `EnableConcurrentExecution()`, and skipping `GeneratedCodeAnalysisFlags.None`.
- **Why It Is a Bad Practice**: Breaks on `using static`, type aliases, and `global::` qualifiers (Correctness); serializes analysis across cores and scans generated files unnecessarily, degrading IDE responsiveness (Performance).
- **Replace With**: `BP-01` (`RegisterCompilationStartAction` + `IOperation` + `SymbolEqualityComparer.Default`).

### `[-]` AP-02: Installing Untrusted Analyzer NuGet Packages Without Supply-Chain Review
- **What It Looks Like**: Adding arbitrary unvetted analyzer/generator packages from NuGet or running third-party builds locally without sandboxing.
- **Why It Is a Bad Practice**: Roslyn analyzers execute arbitrary C# code **inside the compiler process during `dotnet build`** (Security -- full user/CI-secret access, even without running the app!). As noted in `INV-007/04`, compile-time code execution is a major supply-chain vector.
- **Replace With**: Lock trusted packages via NuGet package source mapping + CPM + lockfiles; audit analyzer source/provenance before adopting.

### `[-]` AP-03: Referencing Archived `dotnet/roslyn-analyzers` or Unchecked Dual/Copyleft Licenses
- **What It Looks Like**: Copying old setup guides pointing to `dotnet/roslyn-analyzers` or adding `SonarAnalyzer.CSharp` without legal review of `LGPL-3.0` / newer commercial SSALv1 terms.
- **Why It Is a Bad Practice**: `dotnet/roslyn-analyzers` is archived (`archive @ 4e301e9`, no `LICENSE` file; consolidated into `dotnet/sdk` and `dotnet/roslyn`) (Maintainability). Ignoring analyzer license terms creates compliance blockers in commercial CI (Ops/Licensing).
- **Replace With**: Use SDK-bundled `NetAnalyzers`, `dotnet/roslyn` `BannedApiAnalyzers`/`PublicApiAnalyzers`, and MIT/Apache-2.0 suites (`Meziantou.Analyzer`, `vs-threading`, `ArchUnitNET`).

### `[-]` AP-04: Global `<NoWarn>` Suppression of `IL2026`, `IL3050`, `VSTHRD`, or `CA5xxx`
- **What It Looks Like**: `<NoWarn>$(NoWarn);IL2026;IL3050;VSTHRD002;CA5350</NoWarn>` in `Directory.Build.props`.
- **Why It Is a Bad Practice**: Masks real Native AOT runtime crashes (AOT/Correctness), thread-pool deadlocks (Performance), and weak cryptography findings (Security).
- **Replace With**: Fix root causes, isolate unavoidable interop behind narrow `[UnconditionalSuppressMessage]` with a written justification, or apply `CP-02` narrowly.

## 5. Production Hardening & Review Checklist

- [ ] `Directory.Build.props` sets `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild=true`, `EnableAotAnalyzer=true`, `EnableTrimAnalyzer=true`, and CI `TreatWarningsAsErrors=true`.
- [ ] `BannedSymbols.txt` bans `DateTime.Now`, `Task.Result`/`Wait()`, `BinaryFormatter`, raw SQL helpers, and unapproved reflection APIs for AOT services.
- [ ] `VSTHRD002`, `VSTHRD100`, `VSTHRD110`, `MA0009`, `MA0040`, and `MA0074` are enabled as warnings or errors.
- [ ] Custom analyzers target `netstandard2.0`, call `EnableConcurrentExecution()`, skip generated code, and use `IOperation` + `RegisterCompilationStartAction`.
- [ ] Architecture boundary tests (`ArchUnitNET`) execute in CI for layered or modular monolith solutions.
- [ ] NuGet package source mapping and license review cover every analyzer/generator package (compile-time code execution boundary).
- [ ] Zero blanket `<NoWarn>` entries suppress `IL2026`/`IL3050`/`VSTHRD`/`CA5xxx` diagnostics.

## 6. Source Citations

- Methodology: [`../methodology.md`](../../methodology.md)
- Roslyn Analyzers & Governance: `INV-007/02`
- Native AOT & Ecosystem Support: `INV-003/03`
- Framework Enablers: `INV-007/01`
- Transpiler Security Notes: `INV-007/04`
