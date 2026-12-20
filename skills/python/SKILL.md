---
name: python
description: >-
  Build, harden, and migrate production Python 3.12+ services, APIs, data
  pipelines, and standalone uv/PEP 723 scripts using strict Pydantic v2 DTOs,
  Ruff CI gates, structured asyncio concurrency, strict typing, and zero-copy
  memoryview buffers. USE FOR: Pydantic v2 ConfigDict and model_validate_json,
  TypeAdapter and TaggedUnion schemas, SecretStr and FiniteFloat/Decimal safety,
  Ruff safe-only autofix and security bans, asyncio.TaskGroup and ASYNC2xx
  guards, PEP 695 generics, py.typed libraries, uv/PEP 723 packaging, and PEP
  703 free-threading assessments. DO NOT USE FOR: ML/PyTorch model training,
  F#/.NET services, JVM Java/Kotlin services, or native C/C++/Rust extensions.
license: MIT
compatibility: >-
  Targets Python 3.12+ managed via uv (and PEP 723 inline scripts) with
  Pydantic v2, Ruff, asyncio, and strict mypy/pyright type-checking.
metadata:
  style: tech
---

# Python 3.12+ Production Engineering

This skill carries the domain knowledge needed to design, write, harden, and
ship production Python `3.12+` services, APIs, typed libraries, data pipelines,
and standalone `uv` / PEP 723 automation scripts. The baseline covers Python
`3.12+` (with guarded notes for PEP 703 free-threaded `3.13t+`), `uv`,
Pydantic v2 (`pydantic-core` in Rust), Ruff safe-only AST lint gates,
structured `asyncio.TaskGroup` concurrency, strict static typing (`py.typed`,
`Protocol`, `ParamSpec`, PEP 695 generics), and zero-copy `memoryview` buffers.

## How to use this skill

1. Confirm the runtime (`3.12+` vs. audited `3.13t+`), package shape (backend
   service, typed library with `py.typed`, or standalone PEP 723 script), and
   untrusted ingress boundaries before writing code.
2. Read the **five invariants** below, then open only the single most specific
   reference from the **Capability index** for your task.
3. For end-to-end file layouts and idioms, inspect the matching folder under
   `examples/`.
4. For new services or major changes, run the architecture decision flow in
   `06_architecture_decision_matrix.md` and draft an ADR from
   `assets/adr-template.md`.
5. Walk the **Pre-flight checklist** before declaring work done.

Do not invent Pydantic config keys, Ruff rule codes, or typing constructs. Keep
recommended examples minimal, original, and free of unverified third-party
dependencies.

## Mental model -- five invariants you must hold

These five invariants prevent the majority of production Python security,
correctness, and performance regressions.

1. **Boundary DTOs fail closed.** Untrusted Pydantic v2 models set
   `ConfigDict(frozen=True, extra="forbid", strict=True, hide_input_in_errors=True)`
   and use immutable nested `tuple`/`frozenset` containers. Parse raw UTF-8
   JSON via `model_validate_json` into module-level `TypeAdapter[T]` and
   discriminated `TaggedUnion` types. Never pass external input to
   `model_construct`.
2. **Secrets and numbers are explicit.** Wrap credentials in `SecretStr` or
   `SecretBytes` and compare with `secrets.compare_digest`. Reject `NaN`/`Inf`
   at ingress via `FiniteFloat = Annotated[float, AllowInfNan(False)]`. Build
   `Decimal` from strings (`Decimal("0.10")`, never `Decimal(float)` /
   `RUF032`), and compare floats with `math.isclose` (`RUF069`).
3. **Static security and safe autofixes are non-negotiable.** Gate CI with Ruff
   (`E`, `F`, `B`, `S`, `UP`, `SIM`, `PERF`, `ASYNC`, `RUF`, `SLOT`) using
   **safe-only** `--fix`. Never run `--unsafe-fixes` unattended in CI
   (`RUF015` alters exception semantics). Ban `exec` (`S102`), `pickle`
   (`S301`), `eval` (`S307`), `shell=True` (`S602`), mutable defaults (`B006`),
   and unannotated mutable class attributes (`RUF012`).
4. **Concurrency is structured and non-blocking.** Fan out I/O-bound work with
   `asyncio.TaskGroup` (or retain strong task references with `add_done_callback`
   to satisfy `RUF006`). Keep blocking HTTP, file, subprocess, and sleep calls
   out of `async def` (`ASYNC210`/`220`/`221`/`222`/`230`/`251`). Offload
   CPU-bound work to `ProcessPoolExecutor` or native extensions; adopt PEP 703
   `3.13t+` free-threading only after auditing every C extension.
5. **Typing, memory, and environments stay disciplined.** Default internal value
   objects to `@dataclass(frozen=True, slots=True)`. Ship `py.typed`, prefer
   `Protocol`/`ParamSpec`/`Final`, and never mix PEP 695 `[T]` with legacy
   `Generic[T]` (`RUF053`). Slice large binary buffers with zero-copy
   `memoryview`. Manage all environments with `uv` (`uv.lock` or PEP 723
   inline script headers); never install into system Python.

## Capability index

Use this section as a router. Do not bulk-read every reference. Start with the
single most specific file below and add companions only when crossing a topic
boundary.

Reference filenames are prefixed by category: `01_core`, `02_schemas`,
`03_async`, `04_ruff`, `05_safety`, and `06_architecture`.

- [01_core_runtime_and_uv.md](references/01_core_runtime_and_uv.md): Python
  `3.12+` package shapes, `uv` virtual environments, `uv.lock`, PEP 723 inline
  standalone script metadata, and baseline `pyproject.toml` layout.
- [01_core_typing_and_memoryview.md](references/01_core_typing_and_memoryview.md):
  `py.typed` (PEP 561), `Protocol` (PEP 544), `ParamSpec` (PEP 612),
  `Annotated` (PEP 593), `Final`, `@dataclass(frozen=True, slots=True)`,
  PEP 695 generics (`RUF053`), visibility conventions, and zero-copy
  `memoryview` slicing.
- [02_schemas_pydantic_v2_strict.md](references/02_schemas_pydantic_v2_strict.md):
  Hardened `ConfigDict`, shallow `frozen=True` with `tuple`/`frozenset`,
  Rust-core `model_validate_json`, module-level `TypeAdapter[T]`,
  `TaggedUnion` discriminators, concrete container types, and `model_construct`
  restrictions.
- [02_schemas_secrets_and_numerics.md](references/02_schemas_secrets_and_numerics.md):
  `SecretStr`/`SecretBytes`, `secrets.compare_digest`, `FiniteFloat` /
  `AllowInfNan(False)`, `Decimal(str)` (`RUF032`), `math.isclose` (`RUF069`),
  and Python dict/cache numeric key collisions (`True == 1`, `-0.0 == +0.0`).
- [03_async_taskgroup_and_nonblocking.md](references/03_async_taskgroup_and_nonblocking.md):
  `asyncio.TaskGroup`, `ExceptionGroup`, `RUF006` dangling tasks, `ASYNC2xx`
  blocking-call guards, `PERF203` loop `try`/`except` trade-offs, and GIL vs.
  `ProcessPoolExecutor` vs. PEP 703 free-threaded `3.13t+` boundaries.
- [04_ruff_gates_and_security.md](references/04_ruff_gates_and_security.md):
  Ruff CI rule families (`E`/`F`/`B`/`S`/`UP`/`SIM`/`PERF`/`ASYNC`/`RUF`/
  `SLOT`), safe vs. unsafe autofixes (`RUF015`), security bans
  (`S102`/`S301`/`S307`/`S602`/`S604`), and mutability bans (`B006`/`RUF012`).
- [05_safety_style_rules.md](references/05_safety_style_rules.md): Normative
  RFC 2119 style rules, positive replacement table, Pass 2 PR style checklist,
  and cross-domain scope boundaries.
- [06_architecture_decision_matrix.md](references/06_architecture_decision_matrix.md):
  Read-only Socratic intake Questions 1--6, option trade-off matrix, explicit
  ADR anti-patterns, and MADR ADR / EARS sign-off flow.
- [06_architecture_delivery_pipeline.md](references/06_architecture_delivery_pipeline.md):
  6-phase gated delivery workflow (`Frame` to `Ship`), HITL stop-gates
  (`GATE-1`--`GATE-3`), fix-cycle retry caps, rollback rules, per-phase exit
  checklists, and summary sign-off template.

## Common task playbooks

End-to-end decision sketches combining references for common Python `3.12+`
tasks (strict API ingress DTOs, PEP 723 CLI tools, async fan-out workers, Ruff
CI hardening, typing migrations, and PEP 703 evaluation) are in
[references/common-task-playbooks.md](references/common-task-playbooks.md).

## Pre-flight checklist before declaring work done

Walk every applicable item before shipping or handing off Python `3.12+` code.

- [ ] Runtime (`3.12+` or audited `3.13t+`) and `uv.lock` / PEP 723 header are
  pinned with zero system-Python installs.
- [ ] External Pydantic v2 DTOs set `frozen=True`, `extra="forbid"`,
  `strict=True`, and `hide_input_in_errors=True`, using nested `tuple` /
  `frozenset`.
- [ ] Raw JSON ingress calls `model_validate_json`; `TypeAdapter[T]` is hoisted
  to module scope; discriminated unions use `Literal` + `Field(discriminator=...)`.
- [ ] `model_construct` is absent from all untrusted/external input paths.
- [ ] Secrets use `SecretStr`/`SecretBytes` and `secrets.compare_digest`.
- [ ] External floats use `FiniteFloat` (`AllowInfNan(False)`); `Decimal` uses
  string inputs (`RUF032`); float checks use `math.isclose` (`RUF069`).
- [ ] Zero `exec` (`S102`), `pickle` (`S301`), `eval` (`S307`), or
  `subprocess(..., shell=True)` (`S602`).
- [ ] Zero mutable parameter defaults (`B006`) or unannotated mutable class
  attributes (`RUF012`).
- [ ] Async fan-out uses `asyncio.TaskGroup` or retained task refs (`RUF006`);
  zero blocking calls inside `async def` (`ASYNC2xx`).
- [ ] Internal value types use `@dataclass(frozen=True, slots=True)`; libraries
  ship `py.typed`, explicit `__all__`, and pure PEP 695 generics (`RUF053`).
- [ ] Large binary slicing uses zero-copy `memoryview`.
- [ ] Ruff (`E`/`F`/`B`/`S`/`UP`/`SIM`/`ASYNC`/`RUF`/`SLOT`) runs with
  **safe-only** `--fix` (no unattended `--unsafe-fixes`), plus strict typecheck
  and targeted unit tests.

Report each check as `[+]`, `[-]`, or `[ ]` (not run) with the exact command
and observed result. Do not claim execution or test success for unrun examples.

## Conventions used across this skill

- Checklist notation: `[+]` pass/done, `[-]` fail/not-done, `[ ]` not yet
  assessed.
- RFC 2119 keywords (`MUST`, `MUST NOT`, `SHOULD`) indicate normative
  engineering rules.
- All code snippets target Python `3.12+`, Pydantic v2, Ruff, and `uv`
  without legacy Python `3.8`--`3.10` shims.
- Examples are minimal, original, and self-contained; they intentionally omit
  network calls, third-party secrets, and external frameworks beyond Pydantic v2.

## Where to look inside this skill

This skill is self-contained -- references explain the *why*, assets provide
templates, and examples show the *how*:

- `references/` -- capability-indexed deep dives and task playbooks.
- `assets/adr-template.md` -- 1-page MADR ADR + EARS requirements template for
  architecture intake sign-off.
- `examples/README.md` -- index of bundled minimal examples.
- `examples/pep723_uv_cli/` -- standalone PEP 723 CLI script + `pyproject.toml`
  with `@dataclass(frozen=True, slots=True)`, `Decimal("0.01")`,
  `math.isclose`, and `subprocess.run(..., shell=False)`.
- `examples/pydantic_v2_strict/` -- hardened Pydantic v2 DTOs, module-level
  `TypeAdapter`, `TaggedUnion`, `SecretStr`, and `FiniteFloat`.
- `examples/asyncio_taskgroup/` -- structured `asyncio.TaskGroup` worker,
  cancellation handling, non-blocking async boundary, and PEP 695 helper.
