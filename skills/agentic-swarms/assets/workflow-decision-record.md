# ADR-NNN: Multi-Agent Orchestration & Workflow Governance

- **Status**: Proposed (awaiting user sign-off)
- **Mode**: Interactive | Code DAG | Message-Board Swarm | Runtime SDK Graph

## Context & Decision Drivers

- Task shape (single / parallel / staged / dynamic / loop): fill
- Blast radius & trust level (untrusted repo? prod secrets?): fill
- Cost / latency / iteration budget: fill
- Required deterministic compliance gates: fill

## Considered Options

1. Orchestration Rung (1--8)
2. Concurrency isolation (disjoint paths / isolated `share` or `branch` / `git worktree`)
3. Verification split (author vs independent read-only verifier)

## Decision & Trade-Offs

- **Chosen Design**: selected option
- **Why Not Higher/Lower Rung**: 1--2 concise sentences
- **Accepted Downsides**: key trade-off

## Governance Requirements (EARS + RFC 2119)

- **REQ-01 (Event-Driven)**: WHEN multiple workers edit concurrently, each worker MUST own disjoint paths (or isolated workspace) and land patches before teardown.
- **REQ-02 (Ubiquitous)**: Runtime input/output guardrails MUST expose `tripwire_triggered`, and tool guardrails SHOULD distinguish `allow`, `reject_content`, and `raise_exception`.
- **REQ-03 (Event-Driven)**: WHEN async swarm handoffs occur, messages MUST tag a single `@next-actor`, and any stall monitor MUST stay read-only (`<= 1 alert / 3 ticks`, dormant on `[done]`).
- **REQ-04 (Ubiquitous)**: Authors MUST NOT self-certify completion; a separate read-only verifier MUST inspect final artifacts.

## Sign-Off Gate

- [ ] User confirmed lowest reliable orchestration rung and disjoint ownership.
- [ ] User confirmed hard stop budgets, retry backoff, and workspace landing rules.
- [ ] User confirmed independent read-only verifier role.
