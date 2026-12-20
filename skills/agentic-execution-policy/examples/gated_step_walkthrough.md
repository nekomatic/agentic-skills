# Worked Example: Gated 8-Step Execution

- **Role**: Implementation (Steps 1--8 authorized)
- **Task**: Add a max-retry config field to the webhook dispatcher

## Step 1: Recall
- Searched `workspace:payments-api` memory: retries must use exponential backoff
  with jitter and never retry HTTP `400` responses.

## Step 2: Propose
- Add `max_retries: int = 3` (validated `0 <= max_retries <= 5`) to
  `WebhookConfig` and cover boundary values in `tests/test_webhook.py`.

## Step 3: Brainstorm
- Open question raised: should `max_retries = 0` disable retries immediately?
- Confirmed by user: yes, `0` performs one initial attempt only.

## Step 4: Approve
- User responded: "Approved -- proceed with `0..5` bounds."
- Implementation freeze lifted strictly for `config.py` and `test_webhook.py`.

## Step 5: Record
- Stored decision tagged `workspace:payments-api`: `WebhookConfig.max_retries`
  defaults to `3`, bounds `0..5`, `0` means zero retries (single attempt).

## Step 6: Execute
- Added validation in `src/webhook/config.py`.
- Added unit tests for `-1`, `0`, `3`, `5`, and `6` in `tests/test_webhook.py`.

## Step 7: Review
- Acceptance criteria check:
  - `[+]` `uv run pytest tests/test_webhook.py` -> exit `0` (`12 passed`).
  - `[+]` `uv run ruff check src/webhook/` -> exit `0`.

## Step 8: Correct & Commit Gate
- Verified UTF-8 encoding and clean diff scope (2 files touched).
- Prompted user to review diff and approve local commit before next step.
