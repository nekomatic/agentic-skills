# AGENTS.md

## Build & Verify (Run from root)
- Test (single): `uv run pytest tests/test_core.py -k test_example`
- Test (all): `uv run pytest`
- Lint: `uv run ruff check .`

## Hard Invariants
- Never edit `generated/` manually; regenerate via `uv run scripts/generate.py`.
- Security bans (`.env` reads, destructive deletes, piped remote installs) are
  enforced by deterministic `PreToolUse` hooks and the OS sandbox.
- Keep personal overrides in gitignored `AGENTS.override.md` or `CLAUDE.local.md`.

## Scoped Guidance
- Python API rules: load `.cursor/rules/python.mdc` when editing `src/**/*.py`.
