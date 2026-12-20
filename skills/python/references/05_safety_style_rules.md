# 05. Normative Style Rules & Positive Replacements

## Contents

- [1. Normative Rules (RFC 2119)](#1-normative-rules-rfc-2119)
- [2. Positive Replacement Table](#2-positive-replacement-table)
- [3. Style Review Checklist](#3-style-review-checklist)
- [4. Scope Boundaries](#4-scope-boundaries)

## 1. Normative Rules (RFC 2119)

1. External/untrusted Pydantic v2 DTOs **MUST** configure
   `ConfigDict(frozen=True, extra="forbid", strict=True, hide_input_in_errors=True)`
   and use immutable nested containers (`tuple`, `frozenset`).
2. Raw UTF-8 JSON ingress **MUST** parse via `model_validate_json` (Rust
   `pydantic-core`), hoist `TypeAdapter[T]` to module scope, use `Literal` +
   `Discriminator`/`Tag` unions for `O(1)` dispatch, and prefer concrete
   `list`/`tuple`/`dict` over abstract `Sequence`/`Mapping`.
3. External inputs **MUST NOT** pass into `model_construct` (bypasses all
   validators and `extra="forbid"`). Restrict `model_construct` strictly to
   pre-validated internal cache or DB hydration.
4. Credentials **MUST** use `SecretStr` / `SecretBytes` and constant-time
   `secrets.compare_digest`. External floats **MUST** enforce `FiniteFloat`
   (`Annotated[float, AllowInfNan(False)]`). Exact float `==` (`RUF069`) and
   `Decimal(float)` (`RUF032`) **MUST NOT** appear in production code.
5. CI **MUST** gate with Ruff rule families (`E`, `F`, `B`, `S`, `UP`, `SIM`,
   `ASYNC`, `RUF`, `SLOT`) using **safe-only** `--fix`. Automation **MUST
   NOT** run `--unsafe-fixes` blindly (`RUF015`).
6. Code **MUST NOT** execute untrusted code or shells (`S102` `exec`, `S301`
   `pickle`, `S307` `eval`, `S602` `shell=True`).
7. Functions and classes **MUST NOT** use mutable parameter defaults (`B006`)
   or unannotated mutable class attributes (`RUF012`).
8. Async fan-out **MUST** use `asyncio.TaskGroup`, retain strong references to
   any spawned background task (`RUF006`), and obey
   `ASYNC210`/`220`/`221`/`222`/`230`/`251` non-blocking rules inside
   `async def`.
9. Libraries **SHOULD** ship `py.typed`, explicit `__all__`, `_`-prefixed
   internal helpers, `Protocol` / `ParamSpec` / `Final`, and
   `@dataclass(frozen=True, slots=True)`. Code **MUST NOT** mix PEP 695 syntax
   with legacy `Generic[T]` (`RUF053`). Large binary buffers **SHOULD** slice
   via `memoryview`, and scripts **MUST** use `uv` / PEP 723.
10. PEP 703 free-threaded CPython (`3.13t+`) **MUST** only be adopted after
    auditing every C-extension dependency for thread safety.

## 2. Positive Replacement Table

| Use This (Preferred Python Idiom) | Instead Of (Deprecated / Risky Form) |
| --- | --- |
| `ConfigDict(frozen=True, extra="forbid", strict=True, hide_input_in_errors=True)` | Permissive default `BaseModel` |
| `model_validate_json` + module `TypeAdapter[T]` | Per-call `TypeAdapter(T)` / `json.loads` + dict |
| `Literal` + `Discriminator` tagged union | Linearly backtracking plain union |
| `SecretStr` + `AllowInfNan(False)` + `Decimal("0.1")` | Raw `str` secrets / `NaN` ingress / `Decimal(0.1)` |
| Ruff safe-only `--fix` (`E/F/B/S/UP/SIM/ASYNC/RUF/SLOT`) | Blind `--unsafe-fixes` in CI |
| `subprocess.run([...], shell=False)` / `json.loads` | `shell=True` (`S602`) / `pickle` (`S301`) / `eval` |
| `None` default + `ClassVar` / immutable `tuple` | Mutable default (`B006`) / bare class list (`RUF012`) |
| `asyncio.TaskGroup` + retained task refs (`RUF006`) | Fire-and-forget `asyncio.create_task` |
| `@dataclass(frozen=True, slots=True)` + `memoryview` | Mutable `__dict__` DTO / full `bytes` copies |
| Pure PEP 695 generic syntax + `uv` / PEP 723 | Mixing PEP 695 & `Generic[T]` (`RUF053`) |

## 3. Style Review Checklist

- `[ ]` External Pydantic DTOs set `frozen=True`, `extra="forbid"`, `strict=True`, `hide_input_in_errors=True`.
- `[ ]` `model_validate_json`, module-level `TypeAdapter[T]`, and `Discriminator` unions used.
- `[ ]` `SecretStr`/`SecretBytes`, `AllowInfNan(False)`, `Decimal("...")`, and no exact float `==`.
- `[ ]` Ruff CI gates `E/F/B/S/UP/SIM/ASYNC/RUF/SLOT` with safe-only `--fix`.
- `[ ]` Zero `S102`/`S301`/`S307`/`S602`, `B006`, `RUF012`, or untrusted `model_construct`.
- `[ ]` `asyncio.TaskGroup`, `RUF006`, and `ASYNC210`/`220`/`230`/`251` clean.
- `[ ]` `py.typed`, `frozen=True, slots=True`, `memoryview`, and consistent PEP 695 generics.

## 4. Scope Boundaries

This skill covers pure Python `3.12+` service, library, API boundary, async,
typing, numeric, Ruff, and `uv`/PEP 723 engineering. Defer native C/C++/Rust
extension internals, JVM services, F#/.NET services, and ML/PyTorch training
pipelines to their dedicated domain references.
