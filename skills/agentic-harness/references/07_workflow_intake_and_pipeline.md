# Workflow: Socratic Intake & 6-Phase Delivery Pipeline

Use this workflow when designing or refactoring a repository's instruction
hierarchy, hook contracts, or sandbox posture from scratch.

## Part 1: Read-Only Socratic Architecture Intake

Do **not** write or edit `AGENTS.md`, `CLAUDE.md`, `GEMINI.md`, scoped rules,
or hooks until Questions 1--4 are answered and the 1-page ADR
(`assets/adr-template.md`) is confirmed (`APPROVED`).

1. **Active Providers**: Which coding agents share this repository (Codex,
   Claude Code, Antigravity/Gemini CLI, Copilot, Cursor), and how will thin
   shims (`@AGENTS.md`) point back to one root `AGENTS.md`?
2. **Exact Verification Commands**: What are the minimal copy-pasteable build,
   lint, and **single-test** commands run from the repo root?
3. **Monorepo Nesting & Scoped Rules**: Which package-specific or glob-scoped
   rules belong in nested `AGENTS.md`, `.claude/rules/`, `applyTo`, `.mdc`, or
   lazy `SKILL.md` files to keep root `AGENTS.md` within `40--100` lines?
4. **Hard Rules & Local Overrides**: Which security/policy rules move into
   deterministic hooks and OS sandboxes instead of prose, and are
   `AGENTS.override.md` and `CLAUDE.local.md` gitignored?

### Decision Matrix

| Decision | Recommended Default | Alternative | When Alternative Wins |
| --- | --- | --- | --- |
| Source of Truth | Single root `AGENTS.md` + thin shims | Per-tool copies | Never (drift guaranteed) |
| Standing Budget | `40--100` lines (cap `<= 150L` / `<= 24 KB`) | Large handbook | Split into lazy `SKILL.md` / scoped rules |
| Local Overrides | Gitignored `AGENTS.override.md` / `CLAUDE.local.md` | Tracked personal notes | Never (pollutes team config) |
| Security Rules | Deterministic hooks & sandboxes | Markdown prose | Never sufficient alone |

## Part 2: Gated 6-Phase Delivery Pipeline

```text
1. Audit Existing -> 2. Budget & Split Gate -> 3. Draft Root + Shims
   -> 4. Offload Scoped Rules & Hooks -> 5. Verify Hygiene & Budget -> 6. Ship
```

| Phase | Core Activity | Exit Gate |
| --- | --- | --- |
| 1. Audit Existing | Inventory `AGENTS.md`, `CLAUDE.md`, `GEMINI.md`, `.cursorrules`, `.cursor/rules/*.mdc`, `.github/copilot-instructions.md`, hooks, sandboxes, and local overrides. | Drift, secret, and duplication inventory recorded. |
| 2. Budget & Split Gate | Decide root invariants (`40--100L`, cap `<= 150L` / `<= 24 KB`), monorepo splits, and hook/sandbox boundaries. | **GATE-1** approved before replacing divergent files. |
| 3. Draft Root + Shims | Put exact build/lint/single-test commands at top of `AGENTS.md`; link `CLAUDE.md` via `@AGENTS.md`; emit thin shims. | Root `AGENTS.md` concise; zero directory dumps. |
| 4. Offload Scoped Rules & Hooks | Move stack details into `.claude/rules/`, `applyTo`, `.mdc`, or `SKILL.md`; back security bans with fail-closed hooks and dual-axis sandbox. | **GATE-2** cleared for security and rule offloading. |
| 5. Verify Hygiene & Budget | Verify byte/line budget, zero secrets, gitignored overrides, narrow hook matchers, JSON-only `stdout`, env redaction, and UTF-8 encoding. | Zero blocking findings. |
| 6. Ship | Commit curated files (never raw `/init` dumps) and run an independent read-only Pass 2 review. | **GATE-3** approved before merge. |

### HITL Stop-Gates & Retry Cap

- **GATE-1 (Consolidation)**: Diff summary showing zero lost invariants before
  deleting or replacing divergent `CLAUDE.md`, `GEMINI.md`, or `.cursorrules`.
- **GATE-2 (Security Offload)**: Verified deterministic hook/sandbox backing
  every security rule removed from prose or added to policy.
- **GATE-3 (Merge)**: Budget check and independent Pass 2 review sign-off.
- **Fix-Cycle Cap**: Maximum **3** compaction/fix cycles in Phase 5. If still
  over `150L` / `24 KB`, move depth into `SKILL.md` or scoped rules instead of
  trimming safety invariants.

## Sign-Off Template

```markdown
### Harness Delivery Summary
- Files Updated: AGENTS.md | CLAUDE.md | GEMINI.md | scoped rules | hooks | sandbox
- Root Size: {lines}L / {bytes}B (Cap: <=150L / <=24KB)
- Phase Reached: {1..6} | Status: [+] COMPLETE | [ ] AWAITING GATE-{1|2|3} | [-] ESCALATED
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
```
