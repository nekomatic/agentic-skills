# Examples

Curated minimal skeletons showing how the patterns from `references/` fit
together in Python `3.12+`. Each folder is a focused reference slice -- not a
deployed service or external benchmark suite.

Apply the invariants in `SKILL.md` before copying any snippet, and run your
project's Ruff safe-only checks, strict type checker (`mypy`/`pyright`), and
unit tests in the target environment.

| Folder | Pairs with reference |
| --- | --- |
| `pep723_uv_cli/` | `references/01_core_runtime_and_uv.md`, `references/01_core_typing_and_memoryview.md`, and `references/02_schemas_secrets_and_numerics.md` |
| `pydantic_v2_strict/` | `references/02_schemas_pydantic_v2_strict.md` and `references/02_schemas_secrets_and_numerics.md` |
| `asyncio_taskgroup/` | `references/03_async_taskgroup_and_nonblocking.md` and `references/01_core_typing_and_memoryview.md` |

Read each example top-to-bottom alongside the matching reference. The reference
explains *why*; the example shows *how the pieces wire together*.

All examples are original, minimal, and free of network calls, hardcoded
secrets, or unsafe dynamic execution.
