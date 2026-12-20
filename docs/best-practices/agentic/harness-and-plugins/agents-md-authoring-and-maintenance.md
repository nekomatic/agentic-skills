# `AGENTS.md` Authoring & Cross-Tool Maintenance

- **Investigation**: `INV-037/01`
- **Upstream**: [`rules-hooks-plugins-and-sandboxing.md`](rules-hooks-plugins-and-sandboxing.md) | [`context-engineering-knowledge-and-memory.md`](../context-and-memory/context-engineering-knowledge-and-memory.md)
- **Status**: `BP=5 / CP=2 / AP=3 = 10` decisions (`Stage 4 Skills = Proposed`)

## Decision Summary

| ID | Verdict | Decision | Evidence |
|---|---|---|---|
| `BP-01` | `[+]` | Treat root `AGENTS.md` as single source of truth; link via `@AGENTS.md` / thin shims | `INV-037/01 P01` |
| `BP-02` | `[+]` | Enforce `40`--`100` line sweet spot (hard cap `<= 150` lines / `<= 24 KB`) | `INV-037/01 P02`, `AGH001` |
| `BP-03` | `[+]` | Place exact build, lint, and single-test commands at the top of `AGENTS.md` | `INV-037/01 P03` |
| `BP-04` | `[+]` | Offload stack specifics to path-scoped rules (`.claude/rules/`, `applyTo`, `.mdc`) & `SKILL.md` | `INV-037/01 P04` |
| `BP-05` | `[+]` | Use nested `AGENTS.md` per monorepo package and deterministic hooks for security | `INV-037/01 P05`, `P06` |
| `CP-01` | `[ ]` | Use gitignored `AGENTS.override.md` / `CLAUDE.local.md` strictly for local overrides | `INV-037/01 P07` |
| `CP-02` | `[ ]` | Curate `/init` output aggressively before committing; never commit raw auto-dumps | `INV-037/01 P02`, `P08` |
| `AP-01` | `[-]` | Dumping repo directory trees or generic language tutorials into `AGENTS.md` | `INV-037/01 P08` |
| `AP-02` | `[-]` | Maintaining divergent independent rules across `CLAUDE.md`, `GEMINI.md`, `.cursorrules` | `INV-037/01 P09` |
| `AP-03` | `[-]` | Storing secrets in instruction files or relying on prose alone for security sandboxing | `INV-037/01 P10` |

## Minimal Cross-Tool Template (Original)

```markdown
# AGENTS.md

## Build & Verify (Run from root)
- Test (single): `uv run pytest tests/test_unit.py -k <name>`
- Lint: `uv run ruff check .`

## Hard Invariants
- Never modify `generated/` manually; regenerate via `uv run scripts/gen.py`.
- Keep domain errors explicit (`Result`), never raise bare exceptions across API boundaries.
```

And in `CLAUDE.md` (if teams also use Claude Code):

```markdown
@AGENTS.md
```
