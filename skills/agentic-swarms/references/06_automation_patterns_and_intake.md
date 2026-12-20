# Orchestration Architecture Intake & Automation Patterns

## Part 1: Read-Only Socratic Architecture Intake (`Q1--Q8`)

Before scaffolding `run-workflow` DAGs, swarm rosters, or SDK graphs, answer
Questions 1--8 and confirm `assets/workflow-decision-record.md` (`APPROVED`):

1. **Query Shape & Lowest Rung**: Is the work straightforward (1 agent), a fixed
   chain/router, parallel independent slices, dynamic orchestrator-workers,
   evaluator-optimizer loop, code DAG, message-board swarm, or runtime SDK
   graph?
2. **Isolation & Workspace Landing**: Do parallel editors use disjoint file
   lists or isolated `share`/`branch`/`git worktree` workspaces, and how are
   patches landed before cleanup?
3. **Runtime Guardrails**: Where do `tripwire_triggered` checks, 3-state tool
   guardrails (`allow` / `reject_content` / `raise_exception`), and bounded
   retry backoff (`jitter`, `retry_after`, `is_abort`) apply?
4. **Disjoint Ownership & Verifier Split**: Who owns each path so concurrent
   writers never collide, and who acts as the separate read-only verifier?
5. **Stall & Retry Governance**: Is a read-only stall monitor attached
   (`<= 1 alert / 3 ticks`, dormant on `[done]`)? What `max_iterations` and
   stop budgets apply?
6. **Budget Reserve**: What fraction of token/turn budget is reserved solely
   for synthesizing completed findings if pending slices run out of time?
7. **Schema Contracts**: Which JSON schemas validate stage boundaries in code
   DAGs and tool outputs?
8. **Fallback / Escalation Path**: What exact blocker triggers halting and
   escalating to a human instead of spawning extra retries?

### Mandatory Red-Flag Rejections

- `[-]` Spawning 5 agents for a 1-file lookup.
- `[-]` Self-certifying authors with no independent read-only verifier.
- `[-]` Missing `@mention` wakeup on async handoffs or missing stop budgets.
- `[-]` Killing `share`/`branch` workspaces before landing edits.
- `[-]` Concurrent workers mutating the same shared index or session key.

## Part 2: Non-LLM Recurring Automation Patterns

Do not use an LLM agent when a deterministic script, file watcher, cron timer,
or webhook solves the trigger reliably:

| Pattern | Trigger | Key Production Guard |
| --- | --- | --- |
| Sequential script | Manual / CI step | Idempotent re-runs + explicit exit codes |
| File watcher | File arrival | Wait for stable file size before reading; route bad inputs to `errors/` |
| Scheduled job (`cron` / timer) | Clock schedule | Lock file / mutex preventing overlapping runs; explicit **UTC** |
| API poller / webhook | External event | Exponential backoff, rate-limit headers, schema validation |

### Automation Best Practices

- **Idempotency**: Running twice with identical input yields identical state
  without duplicate side effects.
- **Externalized config**: Keep paths, URLs, thresholds, and credentials in env
  vars or config files -- never hardcoded in scripts.
- **Log everything, alert selectively**: Reserve alerts for actionable
  failures; suppress noisy "all OK" spam.
- **Checkpoint partial failures**: Multi-step pipelines resume from the last
  completed step rather than restarting blindly.
- **Manual override**: Document how to pause, skip, or trigger the job safely
  during incidents.
