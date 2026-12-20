# 04. Ruff CI Gates, Safe Autofixes & Security Bans

## Contents

- [1. Recommended Ruff Rule-Family Baseline](#1-recommended-ruff-rule-family-baseline)
- [2. Safe vs. Unsafe Autofix Discipline (`RUF015`)](#2-safe-vs-unsafe-autofix-discipline-ruf015)
- [3. Critical Security Bans](#3-critical-security-bans)
- [4. Mutable Default & Class-Attribute Bans](#4-mutable-default--class-attribute-bans)
- [5. Recommended `pyproject.toml` Snippet](#5-recommended-pyprojecttoml-snippet)
- [6. Checklist](#6-checklist)

## 1. Recommended Ruff Rule-Family Baseline

Ruff performs fast Rust-based AST analysis across linting and formatting.
Enable these rule families as baseline CI gates:

| Family | Focus | CI Posture |
| --- | --- | --- |
| `E`, `F` | pycodestyle and pyflakes correctness | Error |
| `B` | flake8-bugbear (`B006` mutable default arguments) | Error |
| `S` | Bandit security rules (`S102`/`S301`/`S307`/`S602`/`S604`) | Error (strict) |
| `UP` | pyupgrade modern Python `3.12+` syntax | Error |
| `SIM`, `PERF` | Simplification and perf (`PERF203` loop `try`/`except`) | Warn / Error |
| `ASYNC` | Blocking calls inside `async def` (`ASYNC2xx`) | Error |
| `RUF`, `SLOT` | Ruff-native (`RUF006`/`012`/`015`/`032`/`053`/`069`) & `__slots__` | Error |

Pair `ruff check` with `ruff format --check` and strict `mypy` or `pyright`
in CI.

## 2. Safe vs. Unsafe Autofix Discipline (`RUF015`)

Ruff separates **safe** autofixes (semantics-preserving AST rewrites) from
**unsafe** autofixes (`--unsafe-fixes`, which can change runtime behavior or
exception types).

Example: **`RUF015`** rewrites `list(seq)[0]` to `next(iter(seq))`. On an
empty input, that silently changes the raised exception from **`IndexError`**
to **`StopIteration`**, which can break callers catching `IndexError` or
terminate a generator unexpectedly.

Rules:
- Automated CI and local scripts **MUST** run **safe-only** `ruff check --fix`.
- **MUST NOT** run `--unsafe-fixes` unattended in CI.
- Review any proposed unsafe autofix manually in PR diffs alongside targeted
  unit tests covering empty/edge inputs.
- Never slap file-wide `# noqa` comments to silence security or correctness
  rules.

## 3. Critical Security Bans

| Ruff Rule | Hazard | Safe Replacement |
| --- | --- | --- |
| `S102` | `exec(...)` arbitrary code execution | Structured dispatch, safe DSL, or JSON |
| `S307` | `eval(...)` expression injection | `ast.literal_eval`, `json.loads`, or Pydantic |
| `S301` | `pickle.load`/`loads` RCE via `__reduce__` | `json`, `safetensors`, `ONNX`, or `parquet` |
| `S602` / `S604` | `subprocess.*(..., shell=True)` injection | `subprocess.run([exe, *args], shell=False)` |

Always validate executable names, paths, and option flags before passing an
argument list to `subprocess.run(..., shell=False)`.

## 4. Mutable Default & Class-Attribute Bans

- **`B006` (mutable parameter default)**: `def append_item(items=[]):` shares
  one heap list across every call in the process. Default to `None` and
  allocate inside the function body (`items: list[str] | None = None`).
- **`RUF012` (mutable class attribute)**: Unannotated class-level `list`,
  `dict`, or `set` attributes share state across instances. Annotate truly
  shared constants with `ClassVar[...]` (preferring immutable `tuple` /
  `frozenset`) or use `field(default_factory=...)` on mutable dataclasses.

## 5. Recommended `pyproject.toml` Snippet

```toml
[tool.ruff]
target-version = "py312"
line-length = 100

[tool.ruff.lint]
select = ["E", "F", "B", "S", "UP", "SIM", "PERF", "ASYNC", "RUF", "SLOT"]
```

In CI, execute `ruff check .` and `ruff format --check .` without any unsafe
fix flags.

## 6. Checklist

- `[+]` `E`/`F`/`B`/`S`/`UP`/`SIM`/`PERF`/`ASYNC`/`RUF`/`SLOT` enabled in `pyproject.toml`.
- `[+]` Safe-only `ruff check --fix` locally; zero unattended `--unsafe-fixes` in CI.
- `[+]` Zero `S102`/`S301`/`S307`/`S602`/`S604` findings and zero file-wide `# noqa`.
- `[+]` Zero `B006` mutable defaults or unannotated `RUF012` mutable class attributes.
