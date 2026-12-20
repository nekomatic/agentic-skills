# 05. London TDD, BDD, PBT, Mutation & ArchUnitNET (.NET 8--10)

## Contents

- [Decision Matrix: Specialized Schools & Gates](#decision-matrix-specialized-schools--gates)
- [Executable Architecture Gates (`ArchUnitNET`)](#executable-architecture-gates-archunitnet)
- [Compile-Time CI Roslyn Gates](#compile-time-ci-roslyn-gates)
- [Opt-In Specialized Suites](#opt-in-specialized-suites)
- [Bad -> Good Diff: Prose Architecture vs. Automated Gate](#bad---good-diff-prose-architecture-vs-automated-gate)
- [Verification Checklist](#verification-checklist)

## Decision Matrix: Specialized Schools & Gates

| School / Tool | Apply When | Do NOT Apply When | Trade-Off |
| --- | --- | --- | --- |
| `TNG/ArchUnitNET` (Best Practice) | Clean/Hexagonal/modular monolith solutions enforcing layer boundaries | Tiny single-file scripts with zero layering | Runs in `dotnet test`; Apache-2.0; stops silent rot |
| CI Roslyn Gates (Best Practice) | Every `.NET 8 / 9 / 10` repo (`BannedApiAnalyzers`, `VSTHRD*`, `MA*`) | Never disable globally | Compile-time only; zero runtime cost |
| Contract Snapshots (Trade-Off) | Public NuGet SDKs, OpenAPI specs, versioned DTOs | Volatile HTML/logs with unscrubbed timestamps/secrets | High contract signal; noisy if overused |
| `London` Mockist (Trade-Off) | Thin external-adapter orchestrators verifying exact port calls | Domain logic cores or mixed alongside `Chicago` in one project | Early port discovery; brittle if over-mocked |
| `Reqnroll` BDD (Trade-Off) | API-level `Given/When/Then` business acceptance specs with QA/PM | Low-level utility helpers (glue rot) | Shared ubiquitous language; step maintenance cost |
| `CsCheck` / `FsCheck` (Trade-Off) | Parsers, codecs, pricing math (`decode(encode(x)) == x`) | Simple CRUD mappings | Auto-shrunk edge cases; generator learning curve |
| `Stryker .NET` (Trade-Off) | Differential PR or nightly mutation ratchets on critical domain cores | Every local save (high CPU time) | Kills shallow 100%-coverage illusions |
| R-G-R / `TCR` (Trade-Off) | Opt-in discipline loops on small deterministic changes | Multi-file refactors needing temporary red states | Tight micro-steps; high friction on dirty trees |

## Executable Architecture Gates (`ArchUnitNET`)

Encodes layer and namespace rules as ordinary `dotnet test` assertions so PRs
fail immediately when `Infrastructure` leaks into `Domain`:

```csharp
using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

public sealed class ArchitectureTests
{
    private static readonly Architecture Arch = new ArchLoader()
        .LoadAssemblies(typeof(Order).Assembly, typeof(AppDbContext).Assembly)
        .Build();

    [Fact]
    public void Domain_Must_Not_Depend_On_Infrastructure() =>
        Types().That().ResideInNamespaceMatching("^MyApp\\.Domain")
            .Should().NotDependOnAnyTypesThat().ResideInNamespaceMatching("^MyApp\\.Infrastructure")
            .Check(Arch);
}
```

## Compile-Time CI Roslyn Gates

Pair architecture tests with build-breaking static diagnostics:

| Package / Rule | Catches |
| --- | --- |
| `BannedApiAnalyzers` (`RS0030`) | `DateTime.Now`, `Thread.Sleep`, `BinaryFormatter`, `FromSqlRaw` |
| `PublicApiAnalyzers` (`RS0016`--`RS0037`) | Unintended breaking public API changes on NuGet packages |
| `vs-threading` (`VSTHRD002`/`100`/`110`) | Sync-over-async deadlocks, `async void`, dropped tasks |
| `Meziantou.Analyzer` (`MA0009`/`40`/`74`) | ReDoS regex timeouts, missing `CancellationToken`, culture-unsafe strings |

## Opt-In Specialized Suites

- **Mockist (`London`)**: Isolate strictly to thin orchestrators verifying port interaction contracts (`Received(1)` / `DidNotReceive` on failed guards). Always pair with real adapter/contract verification so mocks cannot drift stale.
- **Property-Based (`CsCheck`)**: Assert round-trip, idempotency, and bounds invariants across randomized inputs:

```csharp
// Example CsCheck round-trip property shape for codecs/parsers:
// Gen.String.Sample(s => Assert.Equal(s, Codec.Decode(Codec.Encode(s))));
```

- **`Stryker .NET` Mutation**: Scope `--mutate` to critical domain assemblies or changed PR files (`since` differential mode) rather than full solution UI/startup files.
- **Snapshots**: Always scrub GUIDs, timestamps, tokens, and environment paths before comparing.
- **`Verify` Snapshot Testing** (MIT): Approve complex HTTP payloads,
 serialized DTOs, email bodies, and public API surfaces with scrubbed
 dynamic fields; keep `.verified.txt` files committed in git and fail CI on
 unreviewed diffs.
- **`CRAP` Score Risk Prioritization**: Combine cyclomatic complexity (`CC`)
 and uncovered branch percentage (`U`) from Coverlet/OpenCover via
 `CRAP(m) = CC^2 * U^3 + CC` to target `Stryker .NET` mutation runs and
 refactors on high-risk methods (`CRAP > 30`) instead of chasing blind 100%
 line coverage.
- **`BenchmarkDotNet` Statistical Rigor**: Never claim performance wins from
 `Stopwatch` micro-loops or `Debug` builds. Run `[MemoryDiagnoser]` in
 `Release`, pin baseline columns (`[Benchmark(Baseline = true)]`), isolate
 noisy background load, and inspect allocation bytes + error margins.

## Bad -> Good Diff: Prose Architecture vs. Automated Gate

```diff
- <!-- wiki/architecture.md: "Domain must never reference Infrastructure." -->
+ // ArchitectureTests.cs (executed on every CI dotnet test run)
+ Types().That().ResideInNamespace("MyApp.Domain")
+     .Should().NotDependOnAnyTypesThat().ResideInNamespace("MyApp.Infrastructure")
+     .Check(Arch);
```

## Verification Checklist

- [ ] `ArchUnitNET` runs automatically inside CI `dotnet test`.
- [ ] `London`, `Reqnroll`, `CsCheck`, and `Stryker .NET` suites stay separated from default `Chicago` domain tests.
- [ ] Snapshot tests scrub all dynamic IDs, timestamps, and sensitive values.
- [ ] `Stryker .NET` runs on nightly/differential CI schedules rather than blocking every inner-loop save.
