# Common Task Playbooks

End-to-end decision sketches combining references inside this skill. Read the
linked deep-dive files before writing production code.

## 1. Add a Strict External JSON Ingress Endpoint / Consumer

1. Read `02_schemas_pydantic_v2_strict.md` and `02_schemas_secrets_and_numerics.md`.
2. Define a `StrictDto` base with `ConfigDict(frozen=True, extra="forbid", strict=True, hide_input_in_errors=True)`.
3. Type nested collections as `tuple`/`frozenset`, secrets as `SecretStr`/`SecretBytes`, and floats as `FiniteFloat = Annotated[float, AllowInfNan(False)]`.
4. Model polymorphic events as a `TaggedUnion` (`Literal` tag + `Field(discriminator="kind")`).
5. Hoist `TypeAdapter[EventUnion]` to module scope and call `.validate_json(raw_utf8)` directly.
6. Add tests verifying unknown fields fail, `NaN`/`Inf` fail, and `ValidationError` output omits secrets.

## 2. Build a Standalone PEP 723 `uv` CLI or CI Gate Script

1. Read `01_core_runtime_and_uv.md` and `01_core_typing_and_memoryview.md`.
2. Start with `# /// script`, `# requires-python = ">=3.12"`, and `# dependencies = []` (unless external packages are justified).
3. Model parsed config and records as `@dataclass(frozen=True, slots=True)`.
4. Invoke external commands exclusively with `subprocess.run([exe, *args], shell=False, check=True)`.
5. Run financial/threshold logic with `Decimal("...")` and `math.isclose(...)`.
6. Execute via `uv run python -B script.py` with zero system-Python installs.

## 3. Implement Concurrent I/O Fan-Out with `asyncio`

1. Read `03_async_taskgroup_and_nonblocking.md`.
2. Scope concurrent calls inside `async with asyncio.TaskGroup() as group:`.
3. Never leave bare `asyncio.create_task` calls (`RUF006`); if detached work is unavoidable, retain handles in a `set` with `add_done_callback(tasks.discard)`.
4. Replace sync HTTP (`requests`), file (`open`), subprocess (`subprocess.run`), and sleep (`time.sleep`) calls with async equivalents or `asyncio.to_thread(...)`.
5. Keep `try`/`except` inside loops when per-item error isolation is required; do not swallow `CancelledError`.

## 4. Harden Ruff CI & Security Gates on an Existing Repo

1. Read `04_ruff_gates_and_security.md` and `05_safety_style_rules.md`.
2. Enable `E`, `F`, `B`, `S`, `UP`, `SIM`, `PERF`, `ASYNC`, `RUF`, and `SLOT` in `pyproject.toml`.
3. Run `ruff check --fix` **without** `--unsafe-fixes` in automated steps; review unsafe fixes (such as `RUF015`) manually with tests.
4. Eliminate `S102`/`S301`/`S307`/`S602`, `B006`, `RUF012`, `RUF032`, `RUF053`, and `RUF069` before relaxing any rule.
5. Add `ruff format --check` and strict `mypy` or `pyright` to CI.

## 5. Migrate Legacy Dataclasses, Unions & Binary Slicing

1. Read `01_core_typing_and_memoryview.md` and `02_schemas_pydantic_v2_strict.md`.
2. Convert internal mutable value objects to `@dataclass(frozen=True, slots=True)` with immutable nested types.
3. Replace mixed PEP 695 `class Box[T]` declarations that also inherit from `Generic[T]` with pure PEP 695 `class Box[T]:` (`RUF053`).
4. Replace repeated `bytes` slice copies on hot binary paths with `with memoryview(buf) as mv:`.
5. Ship a `py.typed` marker and explicit `__all__` on public library modules.

## 6. Evaluate PEP 703 Free-Threaded CPython (`3.13t+`)

1. Read `03_async_taskgroup_and_nonblocking.md` and `06_architecture_decision_matrix.md`.
2. Benchmark first whether `ProcessPoolExecutor` or GIL-releasing native extensions (`numpy`, Rust/C kernels) already satisfy throughput targets.
3. Only proceed to `3.13t+` after listing every third-party C extension and confirming thread safety.
4. Guard any shared mutable state with immutable snapshots or `threading.Lock`, and record the decision in an ADR from `assets/adr-template.md`.
