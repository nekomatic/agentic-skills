# Python Engineering Two-Pass Audit Rubric

## Severity Rules

- **`BLOCK`**: RCE/command injection, secret leakage, unvalidated untrusted input bypass, or silent numeric corruption.
- **`CONCERNS`**: Mutable shared state, event-loop stalls, leaked tasks, unsafe autofix regressions, or unnecessary buffer copies.
- **`INFO`**: Clean `Protocol`/`ParamSpec`/`dataclass(frozen=True, slots=True)`, `uv`/PEP 723, `TypeAdapter[T]` caching.

## Rule Catalog

### 1. Code/Command Injection & Unsafe Deserialization (`BLOCK`)
- **Look for**: `exec` (`S102`), `pickle.load`/`cloudpickle` (`S301`), `eval` (`S307`), or `subprocess.*(shell=True)` (`S602`).
- **Fix**: Replace with JSON/`safetensors`/Pydantic `model_validate_json`, `ast.literal_eval`, and `shell=False` argument lists.

### 2. Permissive Pydantic Models or Unmasked Secrets (`BLOCK`)
- **Look for**: Boundary models omitting `extra='forbid'`, `frozen=True`, `strict=True`, `hide_input_in_errors=True`, or holding API keys as plain `str` compared with `==`.
- **Fix**: Enable strict `ConfigDict`, wrap credentials in `SecretStr`/`SecretBytes`, and compare digests with `secrets.compare_digest`.

### 3. Untrusted `model_construct` Bypass (`BLOCK`)
- **Look for**: Calling `Model.model_construct(...)` on HTTP, queue, or file payloads.
- **Compensating control**: Internal reconstruction from already-validated trusted memory objects.
- **Fix**: Use `model_validate_json` (Rust-core fast path) or module-level `TypeAdapter[T]`.

### 4. `Decimal(float)` & Float Equality Bugs (`BLOCK`)
- **Look for**: `Decimal(0.1)` / `Decimal(float_expr)` (`RUF032`), `a == b` on floats (`RUF069`), or missing `FiniteFloat`/`AllowInfNan(False)` on API numeric fields.
- **Fix**: Construct `Decimal(str(x))`, compare floats with `math.isclose`, and reject `NaN`/`Inf` at ingress.

### 5. Mutable Defaults & Shared Class Attributes (`CONCERNS`)
- **Look for**: `def f(x=[])` (`B006`) or mutable unannotated class-level `list`/`dict` attributes (`RUF012`).
- **Fix**: Use `None` + initialize inside body, `field(default_factory=...)`, and `ClassVar` / immutable tuples.

### 6. Event-Loop Blocking & Dangling Async Tasks (`CONCERNS`)
- **Look for**: `open`, `requests.*`, `time.sleep`, or sync subprocess calls inside `async def` (`ASYNC210`/`220`/`221`/`222`/`230`/`251`), or unreferenced `asyncio.create_task` (`RUF006`).
- **Fix**: Use `asyncio.TaskGroup`, retain strong task references, and use async HTTP/file clients or thread offload.

### 7. Blind Unsafe Ruff Autofixes (`CONCERNS`)
- **Look for**: CI or scripts running `--unsafe-fixes` automatically (e.g., `RUF015` changing `IndexError` into `StopIteration`).
- **Fix**: Apply safe autofixes automatically; review unsafe fixes manually in PR diffs.

### 8. Hot-Loop `try`/`except` & Unnecessary Copies (`CONCERNS`)
- **Look for**: `try`/`except` nested inside tight loops (`PERF203`), slicing large `bytes` copies, or omitting `slots=True` on high-count dataclasses.
- **Fix**: Hoist checks outside hot loops, slice via zero-copy `memoryview`, and enable `@dataclass(frozen=True, slots=True)`.

## Pass 2 False-Positive Filters

- `model_construct` reconstructing from an internal validated DB row is **CLEAN** when documented.
- `subprocess.run(["git", "status"], shell=False)` with constant args is **CLEAN**.
- `TaggedUnion` with explicit `Discriminator`/`Tag` is **INFO**.
