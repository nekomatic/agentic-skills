# ADR-NNN: `AGENTS.md` Instruction Hierarchy

- **Status**: Proposed | Approved
- **Providers**: Codex | Claude Code | Antigravity/Gemini CLI | Copilot | Cursor
- **Line Budget Target**: 40--100 lines (hard cap <= 150 lines / 24 KB)

## Decision

- Root source & shims: `AGENTS.md` + `@AGENTS.md`
- Scoped/nested offloading: `.claude/rules/` | `applyTo` | `.mdc` | `SKILL.md`
- Hook-enforced invariants: security, secret blocking, protected paths

## EARS Acceptance Clauses

- WHEN any provider loads project instructions, THE REPO SHALL route to one root `AGENTS.md` without divergent rule copies.
- WHEN local overrides exist, THE REPO SHALL ignore `AGENTS.override.md` and `CLAUDE.local.md` via `.gitignore`.
- WHEN a policy hook encounters malformed JSON, timeout, or crash, THE HARNESS SHALL fail closed with exit code `2`.
