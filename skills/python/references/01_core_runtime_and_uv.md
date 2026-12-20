# 01. Runtime, Package Shapes, `uv` & PEP 723

## Contents

- [1. Python 3.12+ Baseline & Package Shapes](#1-python-312-baseline--package-shapes)
- [2. `uv` Virtual Environments & Lockfiles](#2-uv-virtual-environments--lockfiles)
- [3. PEP 723 Inline Standalone Scripts](#3-pep-723-inline-standalone-scripts)
- [4. Baseline `pyproject.toml` Structure](#4-baseline-pyprojecttoml-structure)
- [5. Checklist](#5-checklist)

## 1. Python 3.12+ Baseline & Package Shapes

Standardize new services, libraries, and tooling on Python `3.12+` so PEP 695
generics, `asyncio.TaskGroup`, `ExceptionGroup`, and zero-cost `try` blocks
are natively available without version shims.

Classify every deliverable into one of three package shapes before scaffolding:

| Shape | Packaging | Type Marker | Typical Runtime |
| --- | --- | --- | --- |
| Backend service / API | `pyproject.toml` + `uv.lock` | Optional (internal) | GIL default `3.12+` |
| Reusable library | `pyproject.toml` + wheel/sdist | Required `py.typed` (PEP 561) | Supported `>=3.12` |
| Standalone CLI / CI tool | PEP 723 `# /// script` header | Inline annotations | `uv run python -B script.py` |

## 2. `uv` Virtual Environments & Lockfiles

- Never install packages into system Python.
- Manage every project environment exclusively through `uv` with a committed,
  pinned `uv.lock` so CI, containers, and local development resolve identical
  dependency graphs.
- Tag the previous container image or wheel release before deploying so
  rollback stays deterministic if a dependency upgrade regresses.
- Prefer `uv run python -B <script.py>` for automation so bytecode caches are
  not littered into inspected workspaces.

## 3. PEP 723 Inline Standalone Scripts

Use PEP 723 inline script metadata for single-file CLI utilities, diagnostics,
and CI gate scripts. Declare `dependencies = []` when stdlib-only so execution
starts fast and pulls zero external supply-chain risk.

```python
# /// script
# requires-python = ">=3.12"
# dependencies = []
# ///
from __future__ import annotations

import sys


def main() -> int:
    print(f"Python {sys.version_info.major}.{sys.version_info.minor}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
```

Pin minimum Python version bounds (`>=3.12`) explicitly so the script never
silently runs against an older interpreter missing `TaskGroup` or PEP 695
syntax.

## 4. Baseline `pyproject.toml` Structure

Keep project metadata, dependency bounds, Ruff lint gates, and strict type
checker defaults together in `pyproject.toml`:

```toml
[project]
name = "example-service"
version = "0.1.0"
requires-python = ">=3.12"
dependencies = []

[tool.ruff]
target-version = "py312"
line-length = 100

[tool.ruff.lint]
select = ["E", "F", "B", "S", "UP", "SIM", "PERF", "ASYNC", "RUF", "SLOT"]
```

For libraries, also add an empty `py.typed` file at the package root so
downstream `mypy` and `pyright` runs trust your annotations.

## 5. Checklist

- `[+]` Python `3.12+` minimum version declared explicitly.
- `[+]` Project shape classified (service vs. typed library vs. PEP 723 script).
- `[+]` `uv.lock` pinned for projects; `dependencies = []` for stdlib scripts.
- `[+]` Zero system-wide `pip` installs or unpinned runtime ranges.
