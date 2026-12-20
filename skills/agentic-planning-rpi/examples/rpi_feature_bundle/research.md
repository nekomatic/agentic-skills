# Research Checkpoint: Bounded File Upload Validation

- **Mode**: Read-only discovery (zero edits)
- **Context Budget**: ~45% utilized before compaction
- **Verified Commands**:
  - Test (single): `uv run pytest tests/upload/test_validator.py -k test_max_size`
  - Lint: `uv run ruff check src/upload/`

## Current Behavior
- `src/upload/handler.py` reads the full request stream into memory before
  checking content length.
- No MIME allowlist check exists; rejected requests return a raw exception
  string containing the temp directory path.

## Constraints & Risks
- Existing API callers expect JSON errors with stable `code` and `message`
  fields (no internal paths).
- Max configured upload limit is `10 MiB` (`10,485,760` bytes).
