# Adversarial 4-Persona PR Panel Rubric (`.NET 8--10`)

## Contents

- [1. 5-Pillar Evaluation Baseline](#1-5-pillar-evaluation-baseline)
- [2. Persona Lenses & High-Signal Prompts](#2-persona-lenses--high-signal-prompts)
- [3. Cross-Persona Disagreement Tie-Breakers](#3-cross-persona-disagreement-tie-breakers)
- [4. Severity Calibration Table](#4-severity-calibration-table)
- [5. Pass 2 False-Positive Filter Checklist](#5-pass-2-false-positive-filter-checklist)

## 1. 5-Pillar Evaluation Baseline

| # | Pillar | Core Evaluation Questions |
| --- | --- | --- |
| 1 | **Correctness & Concurrency** | Are DI lifetimes, disposal, cancellation, determinism, async/await, and thread safety sound? |
| 2 | **Security & Threat Resistance** | Does it prevent injection, SSRF, path traversal, broken authZ, DoS/OOM, and PII/secret leaks? |
| 3 | **Performance & Memory Profile** | Does it avoid unnecessary LOH allocations, redundant copies, socket exhaustion, and unbounded queues? |
| 4 | **Maintainability, Portability & Native AOT** | Is it trim/AOT-safe (`IsAotCompatible`, source generators) with clean boundaries and cross-platform paths? |
| 5 | **Operational, Licensing & Cost Hygiene** | Is it observable, shutdown-safe, FinOps-conscious, and free of restrictive/commercial license traps? |

## 2. Persona Lenses & High-Signal Prompts

| Persona | Primary Pillars | Concrete `.NET 8--10` Attack / Review Questions |
| --- | --- | --- |
| **Saboteur** | Correctness, Concurrency, Perf/Memory | What happens on empty/max/negative input, duplicate submit, `CancellationToken` cancel mid-flight, slow consumer (`Channel`/`ToAsyncEnumerable`), integer overflow (`checked`), concurrent `DbContext`/`Stateless`/`IServerStreamWriter` calls, or pod `SIGTERM`? |
| **Security Auditor** | Security & Threat Resistance | Where does untrusted data enter? Is `[Authorize]` / tenant scoping / `FallbackPolicy` enforced? Any SSRF (`ConnectCallback`), SQLi (`FromSqlRaw`), path traversal (`IFormFile`), CRLF, `TypeNameHandling`, PII in logs/spans/`ProblemDetails`, or untrusted build-time analyzer/generator? |
| **Architect** | Maintainability, AOT, Ops/Licensing | Does this preserve Vertical Slice vs. Clean boundaries (`ArchUnitNET`)? Any premature 5-project layering or captive DI lifetime? Any `IL2026`/`IL3050`, `Expression.Compile`, reflection scanning, deprecated `ASPDEPR005`, dual-write, or unreviewed commercial/LGPL license? |
| **New Hire** | Maintainability, DX, Operability | Can I tell what happens without tracing 6 indirections? Are error messages actionable with real `traceId`s? Are tests deterministic (`FakeTimeProvider`, `Testcontainers`, consistent TDD school) and resilient to refactors? Is rollback obvious? |

## 3. Cross-Persona Disagreement Tie-Breakers

| Conflict | Resolution Principle |
| --- | --- |
| **Architect** wants Clean layers vs. **New Hire** wants simpler code | Default to single-project Vertical Slice unless multiple delivery hosts or rich domain invariants exist. |
| **Saboteur** wants manual `ArrayPool`/`Span`/DOD vs. **New Hire** wants readability | Require measured hot-path evidence (BenchmarkDotNet / profiler) before introducing pooling or SoA complexity. |
| **Security** wants `BLOCK` vs. **Saboteur/Architect** calls it edge-only | Security exploits with concrete reachable trust boundaries win (`BLOCK`). Purely unreachable internal test helpers downgrade to `INFO`. |
| **New Hire** wants extra comments vs. anti-slop conciseness | Prefer clearer naming/types and concise *"why"* comments; avoid narrating *"what"* the code already says. |

## 4. Severity Calibration Table

| Severity | Merge Action | Qualifying Criteria |
| --- | --- | --- |
| `BLOCK` | Must fix before merge | Exploitable security vulnerability, data loss/corruption, race/crash (`StackOverflow`, OOM, captive `DbContext`), legal/license blocker, or broken Native AOT build. |
| `CONCERNS` | Should fix or track issue | Missing hardening bound, deprecation (`KnownNetworks`), flaky test (`Task.Delay`), inconsistent TDD/layering, or FinOps waste (`AlwaysOnSampler`). |
| `INFO` | Optional polish | Non-blocking ergonomics, naming clarity, or future optimization opportunity. |

## 5. Pass 2 False-Positive Filter Checklist

- `[ ]` Every `BLOCK` cites an **exact** `file:line` and concrete trigger path (not "could theoretically fail").
- `[ ]` Verify environment guards (`IsDevelopment`, test-only projects, ingress TLS) before escalating findings.
- `[ ]` Cap report to highest-impact findings (prioritize all `BLOCK`s; trim nitpicks).
- `[ ]` Ensure zero files were edited and zero builds/tests were executed during the review.
