# 06. Architecture Intake Questions & Decision Matrix

## Contents

- [1. Socratic Intake Questions (1--6)](#1-socratic-intake-questions-1--6)
- [2. Option Trade-Off Matrix](#2-option-trade-off-matrix)
- [3. Anti-Patterns to Reject Explicitly in Every ADR](#3-anti-patterns-to-reject-explicitly-in-adr)
- [4. Stop-Until-Confirmed ADR Flow](#4-stop-until-confirmed-adr-flow)

## 1. Socratic Intake Questions (1--6)

Before scaffolding packages, Pydantic API models, `asyncio` pipelines, or
PEP 723 scripts on a new project or major refactor, confirm all six answers:

1. **Boundary Validation (Pydantic v2 vs. `dataclass`)**: Where do untrusted
   external inputs enter? Will ingress DTOs lock down `ConfigDict(frozen=True,
   extra="forbid", strict=True, hide_input_in_errors=True)`, direct
   `model_validate_json`, module-level `TypeAdapter[T]`, and `TaggedUnion`
   discriminators?
2. **Typing & Internal Value Objects**: Will reusable packages ship `py.typed`,
   run strict `mypy`/`pyright`, type structural contracts with `Protocol`
   (PEP 544), and default internal records to `@dataclass(frozen=True,
   slots=True)`?
3. **Concurrency & CPU Parallelism**: Are workloads I/O-bound
   (`asyncio.TaskGroup` + `RUF006` task tracking + `ASYNC2xx` non-blocking
   guards), or CPU-bound (offload to native SIMD/Rust/C extensions,
   `ProcessPoolExecutor`, or audited PEP 703 `3.13t+` free-threading)?
4. **Numeric & Secret Hygiene**: Will floats at ingress reject `NaN`/`Inf` via
   `FiniteFloat` (`AllowInfNan(False)`), decimals parse from strings
   (`RUF032`), float checks use `math.isclose` (`RUF069`), and secrets use
   `SecretStr` / `secrets.compare_digest`?
5. **Security & Static Gates (Ruff)**: Will CI enforce Ruff
   (`E`/`F`/`B`/`S`/`UP`/`SIM`/`ASYNC`/`RUF`/`SLOT`) with **safe-only** fixes
   (never unattended `--unsafe-fixes`), banning `S102` `exec`, `S301` `pickle`,
   `S307` `eval`, `S602` `shell=True`, `B006`, and `RUF012`?
6. **Zero-Copy Buffers & Packaging (`uv` / PEP 723)**: Which large binary or
   tensor paths should slice with zero-copy `memoryview`, and should standalone
   CLI/CI scripts use PEP 723 `# /// script` headers executed via `uv run`?

## 2. Option Trade-Off Matrix

| Option | Apply When | Do NOT Apply When | Key Risk | Trade-Off |
| --- | --- | --- | --- | --- |
| **Pydantic v2 Strict (`model_validate_json`, `TypeAdapter`)** | Untrusted HTTP/queue/file/CLI JSON ingress needing Rust-core validation | Internal pre-validated hot objects (prefer `dataclass(slots=True)`) | `model_construct` silently skips `extra="forbid"` | Best boundary safety and speed |
| **`@dataclass(frozen=True, slots=True)` + `Protocol`** | Internal domain values and structural contracts with low RAM overhead | Direct untrusted JSON decoding without schema validation | Mutable nested lists break hash/immutability | Zero-dependency stdlib speed |
| **`asyncio.TaskGroup` + `ASYNC2xx`/`RUF006`** | I/O-bound concurrent services needing structured cancellation | CPU-heavy loops (blocks single-threaded event loop) | Calling sync `open`/`sleep`/`requests` in `async def` | Clean sibling cancellation |
| **Native Offload / `ProcessPoolExecutor`** | CPU-bound numeric/ML/parsing work on default GIL CPython | Tiny tasks where IPC serialization dominates | Pickling overhead across processes | True multi-core scaling |
| **PEP 703 Free-Threaded (`3.13t+`)** | Pure-Python multi-core code where all C extensions are verified safe | Unaudited third-party native extensions | Subtle data races in legacy extensions | Shared-memory parallelism |
| **`uv` + PEP 723 Standalone Scripts** | Reproducible CLI utilities and stdlib CI gates (`dependencies = []`) | Long-running multi-package web apps (use full `pyproject.toml`) | Forgetting to pin Python version bounds | Zero system-Python pollution |

## 3. Anti-Patterns to Reject Explicitly in Every ADR

- `[-]` Using `exec` (`S102`), `pickle` (`S301`), `eval` (`S307`), or `subprocess(..., shell=True)` (`S602`).
- `[-]` Mutable default arguments (`B006`) or unannotated mutable class attributes (`RUF012`).
- `[-]` Passing external payloads to `model_construct` or running Ruff `--unsafe-fixes` unattended in CI.
- `[-]` `Decimal(float)` (`RUF032`), exact float equality (`RUF069`), or leaving `AllowInfNan=True` at ingress.
- `[-]` Unreferenced `asyncio.create_task` calls vulnerable to GC loss (`RUF006`).

## 4. Stop-Until-Confirmed ADR Flow

1. Flag unsafe choices immediately during design review.
2. Select justified options and document rejected alternatives from the matrix above.
3. Produce a 1-page MADR ADR + EARS requirements using `assets/adr-template.md`.
4. Confirm sign-off before scaffolding packages, external API schemas, or `3.13t+` runtime targets.
