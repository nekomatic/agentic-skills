# ADR-NNN: Python `3.12+` Service, Validation & Concurrency Architecture

- **Status**: Proposed (awaiting user sign-off)
- **Runtime**: Python `3.12+` (`uv` / PEP 723) | GIL Default / Free-Threaded `3.13t+`
- **Scope**: Boundary Validation | Typing | Concurrency | Ruff Gates | Numerics

## Context & Decision Drivers

- Workload profile (API / data pipeline / CLI script): `<fill>`
- Untrusted external payload exposure: `<fill>`
- CPU vs. I/O bottleneck (native offload needed?): `<fill>`
- Precision & secret-handling requirements: `<fill>`

## Considered Options

1. `<Validation: Strict Pydantic v2 (model_validate_json) vs. frozen dataclass>`
2. `<Concurrency: asyncio.TaskGroup vs. ProcessPool / Native vs. PEP 703>`
3. `<Packaging: pyproject.toml + uv vs. PEP 723 standalone script>`

## Decision & Trade-Offs

- **Chosen Stack**: `<options>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: External Pydantic DTOs MUST set `frozen=True`, `extra="forbid"`, `strict=True`, `hide_input_in_errors=True`, and reject `NaN`/`Inf` via `FiniteFloat`.
- **REQ-02 (Ubiquitous)**: CI MUST run Ruff (`E`/`F`/`B`/`S`/`UP`/`SIM`/`ASYNC`/`RUF`/`SLOT`) with safe-only fixes plus strict `mypy`/`pyright`, banning `S102`/`S301`/`S307`/`S602`, `B006`, and `RUF012`.
- **REQ-03 (Where)**: WHERE async tasks fan out concurrently, the code MUST use `asyncio.TaskGroup` (or strong task references) and keep blocking calls out of `async def`.
- **REQ-04 (Ubiquitous)**: Standalone tools MUST declare PEP 723 metadata and run under `uv run`; large binary slicing MUST prefer zero-copy `memoryview`.

## Sign-Off Gate

- [ ] User confirmed validation boundary, typing rules, and Ruff gate policy.
- [ ] User confirmed concurrency/CPU model and packaging strategy.
- [ ] Ready to proceed with implementation and verification.
