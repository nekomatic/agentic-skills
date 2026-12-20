# Python Engineering: Strict Typing, Pydantic v2, Ruff, Async & Zero-Copy (3.12+)

- **Domain**: `multi-language-engineering` (Subject C, Stage 3 -- Platform-Specific: Python)
- **Target Scope**: Python `3.12+` (`pydantic` v2 Rust-core, `ruff`, `uv` / PEP 723, `asyncio.TaskGroup`, PEP 544/561/593/612/703)
- **Side**: Shared / Backend Services, Data & Tooling Scripts (Subject C Stage 4 Skills = Active)
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-020/04` (`P01`--`P16`) (`pydantic/pydantic @ 779f9c0` MIT, `astral-sh/ruff @ 7fcfebc` MIT)
- **Upstream Subject Links**: Consumes **Subject B** ([`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md), [`simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md)) and **Subject A** ([`type-systems-inference-and-effects.md`](../../pl/compilers-types-vms/type-systems-inference-and-effects.md), [`bytecode-vms-jit-and-resumable-state-machines.md`](../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md)).
- **License Hygiene**: Both inspected upstream repos are **MIT**; all snippets below are minimal and original.

---

## 1. Context & When to Apply

Apply this document when authoring production Python `3.12+` services, API
boundaries, data pipelines, or standalone automation scripts. Python's runtime
is dynamically typed with a single-threaded `asyncio` loop and a default GIL, so
reliability depends on **strict static typing**, **Rust-core schema validation
at boundaries**, **deterministic Ruff CI gates**, and **zero-copy native
offloading** where CPU or memory dominates.

---

## 2. Decision & Justification Matrix (`[+]`, `[ ]`, `[-]`)

| ID | Status | Decision Summary | 5-Pillar Rationale Summary |
| --- | --- | --- | --- |
| `BP-01` | `[+]` | Lock untrusted Pydantic v2 DTOs with `ConfigDict(frozen=True, extra='forbid', strict=True, hide_input_in_errors=True)` | `[P1/P2/P4]` Stops coercion bugs, unexpected fields, secret echoes, and accidental mutation (`P01`) |
| `BP-02` | `[+]` | Use `model_validate_json()`, module-level `TypeAdapter[T]`, `Discriminator`/`Tag` unions, and concrete `list`/`tuple`/`dict` | `[P3/P4]` Routes directly through Rust `pydantic-core` with O(1) union dispatch & reused schemas (`P02`--`P04`, `P08`) |
| `BP-03` | `[+]` | Mask secrets with `SecretStr`/`SecretBytes` and enforce `FiniteFloat`/`AllowInfNan(False)` + `RUF032`/`RUF069` | `[P1/P2]` Timing-safe masking; blocks `NaN`/`Inf` & binary-float decimal corruption (`P05`, `P06`, `P13`, Subject B) |
| `BP-04` | `[+]` | Gate CI with Ruff rule families (`E`/`F`/`B`/`S`/`UP`/`SIM`/`ASYNC`/`RUF`/`SLOT`) and **safe-only** `--fix` | `[P1/P2/P4]` Fast Rust AST enforcement; prevents silent exception-type shifts like `RUF015` (`P09`) |
| `BP-05` | `[+]` | Enforce `asyncio.TaskGroup`, `RUF006` task-ref retention, and `ASYNC210`/`220`/`230`/`251` non-blocking I/O guards | `[P1/P3]` Prevents event-loop stalls and GC-dropped background tasks (`P12`, Subject A) |
| `BP-06` | `[+]` | Ship `py.typed`, use `Protocol`/`ParamSpec`/`Final`/`@dataclass(frozen=True, slots=True)`, `memoryview`, and `uv`/PEP 723 | `[P3/P4/P5]` Strong contracts, lower memory, zero-copy slicing, reproducible envs (`P15`, `P16`) |
| `CP-01` | `[ ]` | `model_construct()` validation bypass *strictly* for pre-validated internal caches or DB hydration | `[P1/P2/P3]` Fast path, but silently skips `extra='forbid'` and every validator (`P07`) |
| `CP-02` | `[ ]` | Hoist `try`/`except` out of tight loops (`PERF203`) when batch-aborting or profile-proven | `[P3/P4]` Small gain on 3.11+ zero-cost `try`; keep inside loop when per-item isolation is needed (`P14`) |
| `CP-03` | `[ ]` | PEP 703 free-threaded CPython (`3.13t+`) opt-in only after auditing C-extension thread safety | `[P1/P3/P4]` Unlocks multi-core Python, but third-party native extensions may still be unsafe (`P15`) |
| `AP-01` | `[-]` | Code execution, unsafe deserialization, or shell injection (`S102` `exec`, `S301` `pickle`, `S307` `eval`, `S602` `shell=True`) | `[P2]` Remote code execution and command injection on untrusted inputs (`P10`) |
| `AP-02` | `[-]` | Mutable parameter defaults (`B006`) or unannotated mutable class attributes (`RUF012`) | `[P1]` Shares one mutable heap object across calls/instances -> cross-request leaks (`P11`) |
| `AP-03` | `[-]` | Running Ruff `--unsafe-fixes` blindly in CI or feeding external input to `model_construct()` | `[P1/P2]` Alters runtime exception semantics (`IndexError -> StopIteration`) or disables validation (`P07`, `P09`) |
| `AP-04` | `[-]` | `Decimal(float)`, exact float `==`, or unguarded `NaN`/`Inf` ingress (`AllowInfNan=True` default) | `[P1/P2]` Binary-float precision loss and non-finite JSON/math propagation (`P06`, `P13`, Subject B) |
| `AP-05` | `[-]` | Bare `asyncio.create_task()`, sync blocking calls in `async def`, or mixed PEP 695/`Generic[T]` (`RUF053`) | `[P1/P3/P4]` Silent task GC loss, event-loop freezes, broken typing (`P12`, `P16`, Subject A) |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+] BP-01`: Strict Pydantic v2 `ConfigDict` Boundaries
- **Why Best Practice**: Defaults are permissive (`extra='ignore'`, `frozen=False`, `strict=False`, `hide_input_in_errors=False`). Hardening external DTOs prevents silent field dropping, string-to-int coercion bugs, mutation aliasing, and secret/PII echoes in `ValidationError` logs (`pydantic/pydantic @ 779f9c0`, `pydantic/config.py` L30, L57--L80, L173--L178). Use immutable nested types (`tuple`/`frozenset`) because Pydantic notes `frozen=True` is faux-immutable for nested mutable containers.
- **Why Not Alternatives**: Leaving default permissive config pushes input validation into ad-hoc handler `if` blocks and leaks raw request values into telemetry.

### `[+] BP-02`: Rust-Core JSON Validation, Reusable `TypeAdapter` & `TaggedUnion`
- **Why Best Practice**: `model_validate_json()` feeds raw UTF-8 bytes directly into `pydantic-core` (Rust), skipping Python `dict` creation (`pydantic/main.py` L769--L815). Hoist `TypeAdapter[T]` to module scope so schemas compile once (`pydantic/type_adapter.py` L69--L120). Use `Literal` + `Field(discriminator=...)` (or `Discriminator` + `Tag`) for O(1) `TaggedUnion` dispatch (`pydantic/types.py` L2888--L2935), and prefer concrete `list`/`tuple`/`dict` over abstract `Sequence`/`Mapping` (`docs/concepts/performance.md` L50--L96).
- **Why Not Alternatives**: Calling `TypeAdapter(T)` inside loops rebuilds schemas on every call; plain unions backtrack linearly with noisy error messages.

```python
from typing import Annotated, Literal
from pydantic import AllowInfNan, BaseModel, ConfigDict, Field, SecretStr, TypeAdapter

FiniteFloat = Annotated[float, AllowInfNan(False)]

class StrictDto(BaseModel):
    model_config = ConfigDict(
        frozen=True,
        extra="forbid",
        strict=True,
        hide_input_in_errors=True,
    )

class TokenEvent(StrictDto):
    kind: Literal["token"]
    api_key: SecretStr
    score: FiniteFloat

class PingEvent(StrictDto):
    kind: Literal["ping"]
    seq: int = Field(ge=0)

EventUnion = Annotated[TokenEvent | PingEvent, Field(discriminator="kind")]
EVENT_ADAPTER: TypeAdapter[EventUnion] = TypeAdapter(EventUnion)

def parse_event(raw_utf8: bytes) -> EventUnion:
    return EVENT_ADAPTER.validate_json(raw_utf8)
```

### `[+] BP-03`: Secret Masking & IEEE-754 / Decimal Hygiene (Subject B)
- **Why Best Practice**: `SecretStr`/`SecretBytes` mask values as `'**********'` in `repr`/`str`/JSON and compare via `secrets.compare_digest()` (`pydantic/types.py` L1802--L1845). Combine `FiniteFloat` (`AllowInfNan(False)`) at ingress with Ruff `RUF032` (`Decimal("1.23")` not `Decimal(1.23)`) and `RUF069` (`math.isclose()`) to enforce Subject B's numeric precision boundaries (`INV-020/04` `P06`, `P13`).
- **Why Not Alternatives**: Allowing default `NaN`/`Inf` propagates non-finite corruption through JSON serializers and ML/analytics pipelines.

### `[+] BP-04`: Ruff Rule-Family CI Baseline & Safe Autofix Separation
- **Why Best Practice**: Ruff enforces `E`/`F`/`B`/`S`/`UP`/`SIM`/`ASYNC`/`RUF`/`SLOT` in milliseconds. Separating **safe** fixes from **unsafe** fixes prevents behavioral drift -- for example `RUF015` rewrites `list(seq)[0]` to `next(iter(seq))`, shifting empty-sequence errors from `IndexError` to `StopIteration` (`astral-sh/ruff @ 7fcfebc`, `docs/linter.md` L339--L365).
- **Why Not Alternatives**: Disabling security (`S`) or Ruff-native (`RUF`) families misses high-severity injection and async bugs; auto-applying `--unsafe-fixes` breaks edge-case contracts silently.

### `[+] BP-05`: Structured `asyncio.TaskGroup` & Non-Blocking Guards (Subject A)
- **Why Best Practice**: `asyncio.TaskGroup` ensures sibling cancellation on failure and prevents orphaned tasks. Enabling `RUF006` catches bare `create_task()` calls vulnerable to weak-reference GC deletion (`asyncio_dangling_task.rs` L13--L20), and `ASYNC210`/`220`/`221`/`222`/`230`/`251` block synchronous `requests`/`open`/`time.sleep`/`subprocess` inside `async def` (`INV-020/04` `P12`). Aligns directly with Subject A's resumable state-machine lifetime discipline.
- **Why Not Alternatives**: Fire-and-forget `create_task()` drops exceptions and tasks nondeterministically under GC pressure.

### `[+] BP-06`: Strict Typing, Zero-Copy `memoryview` & `uv` / PEP 723 Scripts
- **Why Best Practice**: Ship `py.typed`, define structural interfaces via `Protocol` (PEP 544), keep decorator types via `ParamSpec`, lock constants with `Final`, and default internal value objects to `@dataclass(frozen=True, slots=True)` (eliminating `__dict__` bloat and typo attributes; `P16`). Slice large binary/tensor payloads via zero-copy `memoryview(buf)[a:b]`, and package standalone tools as PEP 723 `# /// script` files executed via `uv run` (`P15`).
- **Why Not Alternatives**: Untyped `dict[str, Any]` bags erode refactoring safety; slicing large `bytes` copies O(N) buffers on every frame.

```python
# /// script
# requires-python = ">=3.12"
# dependencies = []
# ///
from dataclasses import dataclass
from typing import Final, Protocol

MAX_FRAME_BYTES: Final[int] = 65_536

class FrameSink(Protocol):
    def write_slice(self, view: memoryview) -> None: ...

@dataclass(frozen=True, slots=True)
class FrameHeader:
    magic: int
    length: int

def forward_payload(buf: bytes, header: FrameHeader, sink: FrameSink) -> None:
    if header.length < 0 or header.length > MAX_FRAME_BYTES:
        raise ValueError("Frame length out of bounds.")
    with memoryview(buf) as mv:
        sink.write_slice(mv[4 : 4 + header.length])  # Zero-copy slice
```

### `[ ] CP-01`: `model_construct()` Fast Hydration (`P07`)
- **Apply Only When**: Rehydrating already-validated internal cache/DB records where profiling proves validation dominates CPU.
- **Do NOT Apply When**: Parsing HTTP, queue, CLI, file, or LLM inputs -- `model_construct()` **silently bypasses `extra='forbid'`** and all validators (`pydantic/main.py` L309--L310).
- **Why Conditional**: Trades safety invariants for speed; isolate behind internal helper functions with explicit comments.

### `[ ] CP-02`: Hoisting `try`/`except` Out of Tight Loops (`PERF203`)
- **Apply Only When**: An error aborts the entire batch or profiling shows exception setup overhead inside a hot inner loop (`try_except_in_loop.rs` L10--L34).
- **Do NOT Apply When**: Per-item failure isolation is required to continue processing remaining items.
- **Why Conditional**: Python 3.11+ zero-cost `try` lowered steady-state cost substantially.

### `[ ] CP-03`: PEP 703 Free-Threaded CPython (`3.13t+`)
- **Apply Only When**: CPU-bound pure Python workloads cannot offload to native SIMD/Rust/C extensions (`numpy`, `onnxruntime`, `pydantic-core`) AND every dependency is verified thread-safe.
- **Do NOT Apply When**: Relying on unverified C extensions or mutable shared globals.
- **Why Conditional**: Standard GIL builds remain safer and simpler; prefer native offloading or `ProcessPoolExecutor` for CPU work by default.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-] AP-01`: Execution, Deserialization & Shell Injection Sinks (`P10`)
- **What It Looks Like**: `eval()`, `exec()`, `pickle.loads()` on untrusted bytes, or `subprocess.run(cmd, shell=True)` (Ruff `S102`, `S301`, `S307`, `S602`/`S604`).
- **Why It Is a Bad Practice**: Direct arbitrary code execution or command injection.
- **Replace With**: `json.loads()` / `ast.literal_eval()` / Pydantic schemas, and `subprocess.run([exe, *args], shell=False)`.

### `[-] AP-02`: Mutable Defaults & Unannotated Mutable Class Attributes (`P11`)
- **What It Looks Like**: `def add(item, bucket=[]):` (`B006`) or `tags: list[str] = []` on a class without `ClassVar` / `default_factory` (`RUF012`).
- **Why It Is a Bad Practice**: Single shared heap object leaks state across callers, requests, or tests.
- **Replace With**: `bucket: list[str] | None = None`, `field(default_factory=list)`, or `ClassVar`.

### `[-] AP-03`: Blind `--unsafe-fixes` & Untrusted `model_construct()`
- **What It Looks Like**: Running `ruff check --fix --unsafe-fixes` unattended in CI, or calling `Model.model_construct(**request_json)`.
- **Why It Is a Bad Practice**: Mutates runtime exception types (`RUF015`) or disables validation entirely (`P07`).
- **Replace With**: Safe-only `--fix` in CI with human review on unsafe fixes; `model_validate_json()` on all external inputs.

### `[-] AP-04`: `Decimal(float)`, Exact Float Equality & `NaN`/`Inf` Ingress
- **What It Looks Like**: `Decimal(0.1)`, `if x == y:` on floats, or default `AllowInfNan=True` on external numeric fields.
- **Why It Is a Bad Practice**: Violates Subject B numeric safety -- leaks binary rounding errors and propagates `NaN`/`Inf` into downstream math/JSON (`P06`, `P13`).
- **Replace With**: `Decimal("0.1")` (`RUF032`), `math.isclose()` (`RUF069`), and `FiniteFloat` (`AllowInfNan(False)`).

### `[-] AP-05`: Dangling Tasks, Blocking Async I/O & Mixed `TypeVar` Syntax
- **What It Looks Like**: Unreferenced `asyncio.create_task()`, sync `time.sleep()`/`open()` inside `async def`, or mixing PEP 695 `[T]` with `Generic[T]` (`RUF053`).
- **Why It Is a Bad Practice**: Tasks disappear on GC, event loops stall under load, and type checkers fail (`P12`, `P16`).
- **Replace With**: `asyncio.TaskGroup` (or strong task set + `discard`), async I/O clients, and consistent PEP 695 generics.

---

## 5. Production Hardening & Review Checklist

- `[ ]` External Pydantic v2 models set `frozen=True`, `extra='forbid'`, `strict=True`, `hide_input_in_errors=True`, and `FiniteFloat` where floats cross boundaries.
- `[ ]` Hot validation uses `model_validate_json()`, module-level `TypeAdapter[T]`, `Discriminator`/`Tag` unions, and concrete `list`/`tuple`/`dict`.
- `[ ]` Secrets use `SecretStr`/`SecretBytes` (never dumped in serializers or logs) and constant-time `secrets.compare_digest`.
- `[ ]` CI runs Ruff (`E`/`F`/`B`/`S`/`UP`/`SIM`/`ASYNC`/`RUF`/`SLOT`) with safe-only fixes + strict `mypy`/`pyright` and ships `py.typed`.
- `[ ]` Zero `S102`/`S301`/`S307`/`S602`, zero `B006`/`RUF012`, zero `RUF032`/`RUF069`, zero `ASYNC2xx`, zero dangling `RUF006` tasks.
- `[ ]` Large buffer slicing uses zero-copy `memoryview`; standalone tools use PEP 723 `# /// script` headers via `uv run`.
- `[ ]` Any numeric cache/IR key hashing handles Python's `True == 1` and `-0.0 == 0.0` quirks (Subject A/B).

---

## 6. Source Citations

- Methodology & 5-Pillar Rubric: [`../methodology.md`](../../methodology.md)
- Primary Investigation: `INV-020/04` (`04-python-engineering-idioms.md`, `P01`--`P16`)
- Upstream Subject Best Practices:
  - Subject B: [`numeric-formats-and-hardware-precision.md`](../../hardware/arithmetic/numeric-formats-and-hardware-precision.md), [`simd-vectorization-and-fast-approximations.md`](../../hardware/arithmetic/simd-vectorization-and-fast-approximations.md)
  - Subject A: [`type-systems-inference-and-effects.md`](../../pl/compilers-types-vms/type-systems-inference-and-effects.md), [`bytecode-vms-jit-and-resumable-state-machines.md`](../../pl/compilers-types-vms/bytecode-vms-jit-and-resumable-state-machines.md)
- Attributed Upstream Repos:
  - `pydantic/pydantic` (`main @ 779f9c0`, MIT): `pydantic/config.py`, `main.py`, `type_adapter.py`, `types.py`, `docs/concepts/performance.md`, `unions.md`
  - `astral-sh/ruff` (`main @ 7fcfebc`, MIT): `docs/linter.md`, `crates/ruff_linter/src/rules/` (`S102`/`S301`/`S307`/`S602`, `B006`, `RUF006`/`012`/`015`/`032`/`053`/`069`, `ASYNC2xx`, `PERF203`)
