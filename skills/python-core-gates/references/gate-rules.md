# Python `3.12+` Engineering Gate Rules

Distilled from cross-source engineering best practices and official documentation
(`pydantic/pydantic` MIT, `astral-sh/ruff` MIT).

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `PYE001` | `ERROR` | `eval(`, `exec(`, `pickle.loads(`, or `subprocess.*(..., shell=True)` (`S102`/`S301`/`S307`/`S602`) | Direct remote code execution or command injection on untrusted input | Use `json.loads` / `ast.literal_eval` / Pydantic and `shell=False` list args |
| `PYE002` | `ERROR` | `model_construct(` called on external/request inputs, or `BaseModel` missing hardened `ConfigDict` (`extra="forbid"`, `frozen=True`, `strict=True`, `hide_input_in_errors=True`) | Silently bypasses validation, accepts unexpected fields, or echoes secrets in error logs | Use `model_validate_json` with strict `ConfigDict` on external DTOs |
| `PYE003` | `ERROR` | Mutable default parameter (`def f(x=[])`, `B006`) or unannotated mutable class attribute (`RUF012`) | Shares one mutable heap object across calls or instances, leaking state | Use `None` sentinel, `field(default_factory=...)`, or `ClassVar` |
| `PYE004` | `ERROR` | `Decimal(<float_literal>)` (`RUF032`) or `AllowInfNan(True)` | Embeds binary rounding noise or admits `NaN`/`Inf` into APIs and JSON | Use `Decimal("...")` strings and `FiniteFloat = Annotated[float, AllowInfNan(False)]` |
| `PYE005` | `ERROR` | Unattended `ruff check... --unsafe-fixes` in CI YAML, shell, or config files | Rewrites semantics silently (e.g., `RUF015` shifts `IndexError` to `StopIteration`) | Run safe-only `--fix` in CI and review unsafe fixes manually |
| `PYE006` | `WARN` | Bare `asyncio.create_task(` (`RUF006`) or blocking sync calls (`time.sleep`, `requests.`, `open(`, `subprocess.run`) inside `async def` (`ASYNC2xx`) | Tasks vanish under GC; sync I/O stalls the single-threaded event loop | Use `asyncio.TaskGroup` or retain task refs; use async clients/executors |
| `PYE007` | `WARN` | Mixed PEP 695 `[T]` with `Generic[T]` (`RUF053`) or unguarded float literal equality `==` (`RUF069`) | Breaks type checkers and produces brittle binary floating-point comparisons | Use pure PEP 695 generics and `math.isclose` |
| `PYE008` | `WARN` | `TypeAdapter(...)` constructed inside a function/loop or `@dataclass` missing `frozen=True, slots=True` | Rebuilds Rust validation schemas repeatedly and inflates per-instance `__dict__` memory | Hoist `TypeAdapter` to module scope; use `@dataclass(frozen=True, slots=True)` |

## Configuration Options

`assets/python-engineering-gate-config.json` supports:

- `disabledRules`: Array of rule IDs (keep empty by default).

## Notes

- Scanner uses stdlib `ast.parse` for Python structure checks and never imports or executes target modules.
- All file paths in JSON output use forward slashes relative to `<target_dir>`.
