# 06. Gated 6-Phase Delivery Pipeline & Exit Checklists

## Contents

- [1. Phase Flow & Hard Stop-Gates](#1-phase-flow--hard-stop-gates)
- [2. Retry Caps & Rollback Protocol](#2-retry-caps--rollback-protocol)
- [3. Phase 1: Frame](#3-phase-1-frame)
- [4. Phase 2: Schema & Runtime Gate](#4-phase-2-schema--runtime-gate)
- [5. Phase 3: Pydantic / Async / Typing Build](#5-phase-3-pydantic--async--typing-build)
- [6. Phase 4: Security, Float & Async Audit](#6-phase-4-security-float--async-audit)
- [7. Phase 5: Hygiene + Ruff / Typecheck / Tests](#7-phase-5-hygiene--ruff--typecheck--tests)
- [8. Phase 6: Ship & Sign-Off Template](#8-phase-6-ship--sign-off-template)

## 1. Phase Flow & Hard Stop-Gates

`1. Frame -> 2. Schema & Runtime Gate -> 3. Pydantic / Async / Typing Build -> 4. Security, Float & Async Audit -> 5. Hygiene + Ruff / Typecheck / Tests -> 6. Ship`

Stop immediately and obtain explicit confirmation before crossing any gate:

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** (Schema & Runtime) | Introducing `model_construct` bypass on internal paths, opting into PEP 703 `3.13t+`, or changing public `py.typed` signatures | Proof of pre-validated trusted source or audited C-extension thread-safety list |
| **GATE-2** (Security & Precision) | Adding subprocess/deserialization calls, overriding `extra="forbid"`/`strict=True`, or permitting `NaN`/`Inf` floats at ingress | Security review confirming zero `shell=True`/`pickle`/`eval` and `FiniteFloat`/`Decimal(str)` proof |
| **GATE-3** (Release) | Publishing wheels/sdist packages or deploying services to production | Clean Ruff safe-only check, pinned `uv.lock`, and independent read-only review sign-off |

## 2. Retry Caps & Rollback Protocol

- **Fix-Cycle Cap**: Max **3** fix cycles in Phase 4 and max **3** cycles in
  Phase 5. After 3 failed cycles, **STOP** and escalate with exact Ruff or
  test logs.
- **Zero Shortcuts**: Never run Ruff `--unsafe-fixes` blindly, add file-wide
  `# noqa`, use `eval`/`pickle`, or weaken `ConfigDict` to silence failures.
- **Rollback**: Keep `uv.lock` pinned and previous container/wheel release
  tagged for immediate rollback.

## 3. Phase 1: Frame

- [ ] Python version (`3.12+`) and `uv` / PEP 723 environment management confirmed.
- [ ] Package shape classified: backend service vs. typed library (`py.typed`) vs. standalone PEP 723 script.
- [ ] PEP 703 free-threaded `3.13t+` opt-in (if requested) flagged for C-extension thread-safety audit.

## 4. Phase 2: Schema & Runtime Gate

- [ ] **GATE-1** approved before using `model_construct`, PEP 703 `3.13t+`, or changing public `py.typed` signatures.
- [ ] Untrusted Pydantic v2 DTO base configures `ConfigDict(frozen=True, extra="forbid", strict=True, hide_input_in_errors=True)`.
- [ ] Nested containers inside `frozen=True` models use immutable `tuple`/`frozenset`.
- [ ] Discriminated unions use `Literal` + `Field(discriminator=...)` (or `Discriminator` + `Tag`).
- [ ] Secret fields use `SecretStr`/`SecretBytes`; numeric fields use `FiniteFloat` (`AllowInfNan(False)`).

## 5. Phase 3: Pydantic / Async / Typing Build

- [ ] Raw JSON ingress calls `model_validate_json` directly into Rust `pydantic-core`.
- [ ] `TypeAdapter[T]` hoisted to module scope (never rebuilt inside loops) with concrete `list`/`tuple`/`dict`.
- [ ] Concurrency uses `asyncio.TaskGroup` with explicit task-reference retention (`RUF006`).
- [ ] Domain types use `@dataclass(frozen=True, slots=True)`, `Protocol`, `ParamSpec`, and `Final`.
- [ ] Binary/buffer slicing uses zero-copy `memoryview` instead of redundant copies.
- [ ] `try`/`except` loop hoisting (`PERF203`) applied only when batch-aborting or profile-proven.

## 6. Phase 4: Security, Float & Async Audit

- [ ] **GATE-2** approved before adding subprocess/deserialization calls, loosening `ConfigDict`, or allowing `NaN`/`Inf` floats.
- [ ] Zero `S102` (`exec`), `S301` (`pickle`), `S307` (`eval`), or `S602` (`shell=True`).
- [ ] Zero mutable parameter defaults (`B006`) or unannotated mutable class attributes (`RUF012`).
- [ ] Zero `model_construct` calls receiving untrusted/external inputs.
- [ ] Zero `Decimal(float)` (`RUF032`), exact float `==` (`RUF069`), or unguarded `AllowInfNan(True)` ingress.
- [ ] Zero bare `asyncio.create_task`, sync blocking calls inside `async def` (`ASYNC210`/`220`/`230`/`251`), or mixed PEP 695/`Generic[T]` (`RUF053`).

## 7. Phase 5: Hygiene + Ruff / Typecheck / Tests

- [ ] Retry counter tracked (max **3** fix cycles before escalating).
- [ ] Null/error safety: explicit `None`/union narrowing; zero unchecked `Any` leaks across boundaries.
- [ ] Immutability: `frozen=True` Pydantic models/dataclasses with `tuple`/`frozenset` nested fields.
- [ ] Zero-copy: `model_validate_json` Rust core and `memoryview` slicing.
- [ ] Accessibility: `_`-prefixed internal helpers and explicit `__all__` on public library modules.
- [ ] Ruff CI gates (`E`/`F`/`B`/`S`/`UP`/`SIM`/`ASYNC`/`RUF`/`SLOT`) pass with **safe-only** `--fix`.
- [ ] Tests cover malformed JSON, `extra="forbid"`, `NaN`/`Inf` rejection, `SecretStr` redaction, and `TaskGroup` cancellation.

## 8. Phase 6: Ship & Sign-Off Template

- [ ] **GATE-3** approved before publishing wheels/sdists or deploying services.
- [ ] `uv.lock` pinned cleanly (or standalone PEP 723 metadata verified with `dependencies = []` / minimal deps).
- [ ] `py.typed` marker included for distributed typed libraries.
- [ ] Independent Pass 2 read-only audit completed against security, schema, async, and numeric invariants.

```markdown
### Pipeline Summary
- Runtime: Python <3.12|3.13|3.13t> | Packaging: <uv project|PEP 723|library py.typed>
- Phase Reached: <1..6> | Status: [+] COMPLETE | [ ] AWAITING GATE-<1|2|3> | [-] ESCALATED
- Fix Cycles Used: Audit <N>/3 | Verify <N>/3
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- Hygiene: StrictConfigDict [ ] | SafeRuffOnly [ ] | FiniteFloat/Decimal [ ] | TaskGroup [ ]
- Next Step: Hand off for independent Pass 2 read-only audit
```
