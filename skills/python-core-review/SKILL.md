---
name: python-core-review
description: >-
  Read-only Pass 2 critic auditing Python 3.12+, Pydantic v2, Ruff configs, asyncio
  concurrency, and security hygiene. USE FOR: Two-pass reviews of
  exec/eval/pickle/shell=True (S102/S301/S307/S602), mutable defaults (B006/RUF012),
  missing extra='forbid'/frozen=True/SecretStr in Pydantic v2, unguarded
  model_construct, blocking calls inside async def (ASYNC2xx), dangling asyncio
  tasks (RUF006), Decimal(float) rounding bugs (RUF032), float equality (RUF069),
  and unsafe Ruff autofixes (RUF015). DO NOT USE FOR: C/C++/Rust native reviews, Java/Kotlin reviews, or
  authoring new Python services from scratch.
license: MIT
allowed-tools: Read Grep Glob
compatibility: "Python 3.12+ (Pydantic v2, Ruff, uv/PEP 723, asyncio); read-only Pass 2 audit (no execution)"
metadata:
  style: review
  domain: multi-language-engineering
  scope: platform-specific
  read-only: "true"
---

# Python Engineering Two-Pass Critic

Source: cross-source engineering synthesis (`pydantic`, `ruff`, MIT).

## Core Safety & Read-Only Rules

1. **MUST NOT modify repository files** unless explicitly asked to apply a specific diff.
2. **No execution**: Use `Read`, `Grep`, and `Glob` only. Never run `python`, `uv`, `pytest`, `pip`, or `ruff` on inspected code.
3. **Full rubric**: Load [references/audit-rubric.md](references/audit-rubric.md) before finalizing Pass 1 and Pass 2.

## Two-Pass Review Protocol

### Pass 1 -- Defect Scan
- Inspect Pydantic models (`ConfigDict`, `model_construct`, `SecretStr`, `FiniteFloat`), security sinks (`eval`/`exec`/`pickle`/`subprocess`), mutable defaults (`B006`/`RUF012`), `asyncio` tasks/blocking I/O (`ASYNC2xx`/`RUF006`), numeric code (`Decimal(float)`, `==` on floats), and `pyproject.toml` Ruff settings.
- Record hits matching the rubric categories in [references/audit-rubric.md](references/audit-rubric.md) with severity (`BLOCK` / `CONCERNS` / `INFO`), exact `file:line`, and evidence.

### Pass 2 -- Verification & Minimal Diff Proposal
- Check compensating controls: `model_validate_json`, module-level `TypeAdapter[T]`, `secrets.compare_digest`, `asyncio.TaskGroup`, `memoryview`, `uv.lock`/PEP 723, and safe-only Ruff autofix flags.
- Emit verdict (`BLOCK` / `CONCERNS` / `CLEAN`) and minimal unified diffs inline without editing disk.

## Output Contract

```markdown
## Python Engineering Verdict: BLOCK | CONCERNS | CLEAN
- Scope: <files reviewed>
- Surface: <Pydantic | Asyncio | Security | Numeric | Ruff/Packaging>

| # | Severity | Rule | Location | Evidence | Verified Fix |
| --- | --- | --- | --- | --- | --- |
| 1 | BLOCK | Anti-Pattern | `loader.py:18` | `pickle.loads(untrusted)` | Replace with JSON + Pydantic `model_validate_json()` |

### Minimal Diff Proposals
(concise fenced `diff` blocks for BLOCK / CONCERNS only)

### False Positives Filtered (Pass 2)
- <`model_construct` strictly on already-verified internal cache hit kept and why>
```

## Top High-Signal Checks

| Rule | Severity | What Triggers It | Preferred Replacement |
| --- | --- | --- | --- |
| Anti-Pattern | `BLOCK` | `exec`/`eval`/`pickle`/`shell=True` (`S102`/`S301`/`S307`/`S602`) | Safe parsers (`ast.literal_eval`/JSON), `subprocess` arg list |
| Anti-Pattern | `BLOCK` | Pydantic missing `extra='forbid'`, `hide_input_in_errors`, or `SecretStr` | Strict `ConfigDict(frozen=True, extra='forbid', strict=True)` |
| Anti-Pattern | `BLOCK` | `model_construct` on untrusted external input bypassing validation | `model_validate_json` / cached module-level `TypeAdapter[T]` |
| Anti-Pattern | `BLOCK` | `Decimal(float_expr)` (`RUF032`) or `==` on floats (`RUF069`) | `Decimal(str(x))`, `math.isclose`, `FiniteFloat`/`AllowInfNan(False)` |
| Anti-Pattern | `CONCERNS` | Mutable default args (`B006`) or mutable class attrs (`RUF012`) | `None` sentinel + factory, `ClassVar`, `frozen=True` |
| Anti-Pattern | `CONCERNS` | Blocking calls in `async def` (`ASYNC2xx`) or dangling tasks (`RUF006`) | `asyncio.TaskGroup`, strong task ref set, async clients / thread offload |
| Anti-Pattern | `CONCERNS` | Blanket unsafe Ruff autofix (`RUF015` altering exception behavior) | Separate safe vs unsafe autofix review; pin `uv.lock`/PEP 723 |
| Anti-Pattern | `CONCERNS` | Hot-loop `try`/`except` (`PERF203`) or copying bytes instead of `memoryview` | Hoist exception handling, use `memoryview`, `slots=True` |
