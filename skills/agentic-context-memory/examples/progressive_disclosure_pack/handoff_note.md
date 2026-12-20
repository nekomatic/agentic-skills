# Handoff: schema-migration-prep

- **Baseline Commit**: `a1b2c3d`
- **Context Budget**: ~48% utilized prior to phase reset
- **Verified Facts**:
  - `src/storage/repo.py:42-88` uses parameterized SQL queries with explicit timeout.
  - `tests/storage/test_repo.py:15` covers rollback on constraint violation.
- **Next Action**:
  1. Write failing test for duplicate-key upsert returning `(found=True, replaced=False)`.
  2. Implement atomic check-and-replace inside one transaction.
  3. Run `uv run pytest tests/storage/test_repo.py -k test_upsert`.
- **Open Blockers**:
  1. Confirm retention TTL (30 vs 90 days) for soft-deleted rows.
