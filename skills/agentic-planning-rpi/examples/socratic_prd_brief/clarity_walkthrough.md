# Socratic Clarification & Scored PRD Brief

## Initial Request
"Add audit logging to our admin actions."

## Clarity Score Progression
- **Round 0**: `42/100` (Functional `12/30`, Technical `8/25`, Implementation `10/25`, Business `12/20`)
- **Round 1 (3 targeted questions)**: retention period, sink storage, PII redaction rules.
- **Round 2 (2 targeted questions)**: failure mode when sink is down, actor ID format.
- **Final Score**: `94/100` (threshold `>= 90` cleared).

## Approved Approaches Comparison
| Approach | Trade-Off | Choice |
| --- | --- | --- |
| Synchronous DB write inside request tx | Strong consistency; adds write latency | Selected (compliance priority) |
| Async in-memory queue | Lower latency; risks event loss on crash | Rejected (anti-goal: silent drop) |

## Key PRD Acceptance Clauses
- `[ ]` Every admin mutation writes `(actor_id, action, target_id, utc_iso8601, outcome)` atomically.
- `[ ]` Request body secrets (`password`, `token`, `api_key`) are redacted before write.
- `[ ]` Audit retention policy enforces `365` days via scheduled archival job.
