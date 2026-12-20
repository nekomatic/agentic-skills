# Aspire, Test Stack & Reactive/Monadic Decision Matrix (.NET <= 10)

Use after gathering answers to Questions 1--6.

## Local Orchestration & Modern Testing Options

| Option | Apply When | Do NOT Apply When | Key Risk | .NET <= 10 Impact |
| --- | --- | --- | --- | --- |
| `.NET Aspire` (`AppHost` + `ServiceDefaults`) | `.NET`-centric multi-service teams wanting typed discovery, OTel dashboard, `Aspire.Hosting.Testing`, and `aspire start --isolated` | Non-.NET polyglot teams already standardized on Compose/Helm | Treating dev `AppHost` secrets as prod deployment config | First-class on `.NET 8/9/10` |
| Docker Compose | Polyglot repos or ops pipelines requiring identical YAML locally and in CI | Pure `.NET` teams losing typed service-discovery ergonomics | Port collisions across parallel worktrees | Works with any container runtime |
| `TUnit` | Greenfield suites, parallel-by-default isolation, Native AOT test execution | Large legacy `xUnit` suites with zero migration budget | Newer third-party analyzer/IDE plugin ecosystem | Source-generated, AOT-capable |
| `xUnit v3` | Existing `xUnit` investments needing minimal migration friction | Requiring AOT-native source-gen test execution out of the box | Reflection discovery overhead | Broad ecosystem maturity |
| `AwesomeAssertions` / `Shouldly` | Teams requiring OSS licenses (Apache-2.0 / BSD) without commercial fees | Blindly upgrading to commercial `FluentAssertions` v8+ | Hallucinated API differences during migration | Verify exact package & method names |
| `Verify` Snapshots | Public JSON/OpenAPI/email/SQL query-plan approval tests | Volatile timestamps, GUIDs, tokens, or unreviewed `.verified.*` auto-accept | Secret leaks or noisy churn diffs | Mandatory scrubber rules |

## Reactive & Monadic Boundary Options

| Option | Apply When | Do NOT Apply When | Key Risk | .NET <= 10 Impact |
| --- | --- | --- | --- | --- |
| `Cysharp/R3` (`1.3+`, MIT) | Long-lived push streams needing `OnErrorResume`, `TimeProvider`/`FrameProvider`, `ObservableTracker` | Producer/consumer backpressure (use bounded `Channel<T>`) | Silent concurrency bugs without `Synchronize` | Zero `IScheduler` bloat |
| `System.Reactive` (`Rx .NET`, MIT) | Integrating with existing `IObservable<T>` libraries | New UI/event pipelines hit by fatal `OnError` unsubscribes | Subscription dies on first error; `IQbservable` fails AOT | Avoid `ToAsyncEnumerable` OOM |
| `ErrorOr` / `Dunet` (`[Union]`) | Pragmatic ASP.NET Core / VSA teams wanting exhaustive matches & RFC 9457 mapping | Expecting catch-all `_ =>` arms to preserve safety | Returning raw internal error descriptions | Low ceremony, AOT-friendly |
| Custom LINQ-Comprehension Monad | Focused domain library needing `Select` + 3-arg `SelectMany(bind, project)` + `Where` | Re-inventing full `LanguageExt` ecosystem across huge teams | Missing async `Task`/`ValueTask` overloads or allocations | Keep `readonly struct` where hot |
| `OneOf` / `FluentResults` | `OneOf` for closed lightweight unions; `FluentResults` for rich metadata/reasons | Mixing 3 competing `Result` libraries inside one assembly | Fragmented error mapping at HTTP edges | Pick one library per bounded context |

## Anti-Patterns to Reject Explicitly in ADR

- `[-]` Upgrading to `FluentAssertions` v8+ without acknowledging its commercial license requirement.
- `[-]` Treating `R3` or `Rx .NET` as a backpressured queue instead of `Channel.CreateBounded<T>`.
- `[-]` Committing unscrubbed `Verify` `.verified.*` files containing GUIDs, timestamps, or credentials.
- `[-]` Hardcoding `localhost` ports inside Aspire `AppHost` tests instead of `CreateHttpClient` / service discovery.
- `[-]` Mixing `ErrorOr`, `OneOf`, `FluentResults`, and exceptions across the same service boundary.
