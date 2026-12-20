# ADR-NNN: Testing Strategy, Observability & FinOps Policy

- **Status**: Proposed (awaiting user sign-off)
- **Target Framework**: `.NET 8` | `.NET 9` | `.NET 10`
- **TDD School**: Classical (`Chicago`) | Mockist (`London`) *(pick strictly one)*

## Context & Decision Drivers

- CI Docker availability & target suite duration: `<fill>`
- High-risk core modules (mutation / property test scope): `<fill>`
- OTel Collector tier availability & monthly ingest budget: `<fill>`
- Deployment orchestrator & graceful shutdown SLA: `<fill>`

## Considered Options

1. `<Option A>`
2. `<Option B>`
3. `<Option C>`

## Decision & Trade-Offs

- **Chosen Option**: `<option>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: Unit tests MUST use `FakeTimeProvider` instead of `DateTime.UtcNow` or `Task.Delay`.
- **REQ-02 (Ubiquitous)**: OTLP exporters MUST use TLS and redact secrets/PII from spans and tags.
- **REQ-03 (Unwanted Behavior)**: IF a database dependency degrades, THEN `/healthz/live` MUST still return `200` while `/healthz/ready` returns `503`.
- **REQ-04 (Unwanted Behavior)**: IF an HTTPS endpoint carries CSRF/session secrets with reflected input, THEN response compression MUST be disabled.

## Sign-Off Gate

- [ ] User committed to ONE TDD school (`Chicago` or `London`).
- [ ] User approved sampling strategy, probe split, and `BREACH` posture.
- [ ] Ready to hand off (`dotnet-observability-and-testing` / `tdd chicago` / `tdd london`).
