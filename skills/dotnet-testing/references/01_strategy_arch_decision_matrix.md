# Testing, Observability & FinOps Decision Matrix (.NET <= 10)

Use after gathering answers to Questions 1--6.

## Testing Strategy Options

| Option | Apply When | Do NOT Apply When | Key Risk | .NET <= 10 Impact |
| --- | --- | --- | --- | --- |
| `Chicago` State-Based TDD (Default) | ASP.NET Core, domain services, refactor resilience | Mixing with London mockist rules in same repo | Requires clean DB/I/O boundary | `WebApplicationFactory` + `Testcontainers` |
| `London` Mockist TDD (Opt-In) | Explicit outside-in interaction discovery | Default CRUD suites / refactors | Over-mocked brittle tests | Separate plugin profile only |
| `IClassFixture` Container Reuse + `Respawn` | Multi-test integration suites amortizing DB startup | Tests mutating global roles/schemas without reset | Order-dependent flakes | Huge CI speed gain |
| Snapshot / Approval Tests | Public NuGet/OpenAPI/JSON contracts | Unscrubbed dynamic IDs, timestamps, secrets | Noisy PR diffs / secret leak | Pair with `PublicApiAnalyzers` |
| `Reqnroll` / `CsCheck` / `Stryker .NET` | Acceptance specs, parser/math invariants, high-risk core | Blanket use on trivial CRUD endpoints | Slow CI run times | Run in targeted opt-in stage |
| `TUnit` vs `xUnit v3` | `TUnit` for greenfield/AOT source-gen tests; `xUnit v3` for legacy ecosystems | Mixing two runners casually inside one test project | Newer IDE/plugin quirks vs reflection cost | Commit once per repo |
| `AwesomeAssertions` / `Shouldly` | OSS license compliance (Apache-2.0 / BSD) | Unapproved `FluentAssertions` v8+ commercial usage | API hallucination during migrations | Verify real package APIs |
| `Verify` + `CRAP` Score | Contract/email/DTO snapshots + prioritizing complex uncovered methods | Unscrubbed GUIDs/timestamps/secrets or blindly gating trivial getters | Noisy diffs or secret leaks in `.verified.*` | Pair with `Stryker .NET` |
| `BenchmarkDotNet` (`MemoryDiagnoser`) | Hot-path allocation/throughput changes with statistical baselines | Running benchmarks inside ordinary unit-test CI steps | Dead-code elimination or noisy shared-runner timing | Isolate dedicated perf job |

## Observability, FinOps & Probe Options

| Option | Apply When | Do NOT Apply When | Key Risk | .NET <= 10 Impact |
| --- | --- | --- | --- | --- |
| OTLP + `ParentBasedSampler` (Head) | Small/medium services without Collector tier | High-QPS prod with `AlwaysOnSampler` | Runaway APM/ingest cost | Enforce TLS + redacted tags |
| OTel Collector Tail Sampling | Collector tier available; capture `100%` errors/slow + `1--5%` OK | Single-service deploys with no collector | Extra infra complexity | Optimal FinOps ratio |
| Selective Compression (`br`/`gzip`) | Large non-secret JSON/text payloads (`EnableForHttps=false`) | Secret-bearing HTTPS (`BREACH`), `<1 KB`, PNG/ZIP, internal LAN `sendfile` | `BREACH`/`CRIME` oracle leak | Set `Vary` header explicitly |
| Split `/healthz/live` & `/healthz/ready` | All Kubernetes / orchestrated deployments | Single `/healthz` checking DB for liveness | Restart storms on DB blip | Built-in tag filtering |
| `DATAS` Dynamic GC + Graceful Drain | Containerized `.NET 9/10` workloads | Hard-kill deployments with no `preStop` | 502s / bloated pod RSS | `.NET 9/10` default |

## Anti-Patterns to Reject Explicitly in ADR

- `[-]` `EF Core InMemory` as sole database integration test, or `DateTime.UtcNow` + `Task.Delay` in unit tests.
- `[-]` Plaintext `http://` OTLP exporters or sensitive tokens inside trace/metric tags.
- `[-]` Over-mocked tautological tests or blending `Chicago` and `London` TDD schools in one repo.
- `[-]` Prose-only architecture rules with zero `ArchUnitNET` / Roslyn CI gate.
- `[-]` Using `[Fact(Skip=...)]`, `Task.Delay`, `#pragma warning disable`, or unscrubbed `Verify` snapshots to hide flaky/failing tests.
