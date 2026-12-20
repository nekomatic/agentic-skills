# Instruction Budgets, Discovery Hierarchy & Command-First Layout

Always-on instruction files consume attention budget on **every single turn** of
a session. Unbounded rule growth dilutes attention across critical invariants
and accelerates context rot.

## Upward Discovery & Deduplication Order

1. **Global user baseline**: personal defaults, OS/shell rules.
2. **Repository root**: `AGENTS.md` / `CLAUDE.md` / `GEMINI.md` holding shared
   commands, architectural boundaries, and non-negotiable security pointers.
3. **Directory / glob-scoped JIT rules**: loaded only when touching matching
   paths (`.claude/rules/`, Copilot `applyTo`, Cursor `.mdc`).
4. **Path deduplication**: resolve symlinks and relative paths before merging
   so identical instruction files are never injected twice per turn.

## Recommended Budget Tiers

| Tier | Per-File Budget | Aggregate Always-On Cap | When Exceeded |
| --- | --- | --- | --- |
| Sweet-Spot Root (`AGENTS.md`) | `40--100` lines (`<= 8 KB`) | Keep core crisp | Offload depth to scoped rules or `SKILL.md` |
| Hard Repo Ceiling | `<= 150` lines / `<= 24 KB` (`24,576` B) | `<= 20,000` tokens aggregate | Demote overflow to on-demand file pointers |
| Antigravity Per-File Limit | `24,000` bytes / file after include expansion | `20,000` tokens aggregate | Split before silent truncation drops rules |
| Path-Scoped Rule | `<= 60` lines per glob | Loaded lazily per active file | Split by subsystem directory |

## Command-First Layout

Place exact verification commands directly under the title so agents run them
immediately without guessing flags:

```markdown
# AGENTS.md

## Build & Verify (Run from root)
- Test (single): `uv run pytest tests/test_unit.py -k test_name`
- Lint: `uv run ruff check .`

## Hard Invariants
- Never edit `generated/` manually; regenerate via `uv run scripts/gen.py`.
- Security bans (.env reads, force pushes) are enforced by hooks + sandbox.
```

- Show a **single-test** invocation alongside full-suite commands so iterative
  verification stays fast.
- Explicitly name required runners (`uv run`, `npx`, PowerShell vs `sh`) and
  prohibited tools (for example no global `pip` or `npm`).

## Curating Auto-Generated `/init` Output

- Treat `/init` output strictly as raw scratch input.
- Delete full directory trees, obvious dependency catalogs, and generic
  framework tutorials before committing.
- Retain only non-obvious constraints, ownership rules, failure traps, and
  verified commands.

## High-Cost Anti-Patterns

- `[-]` **Directory-tree dumps**: stale immediately and waste standing tokens.
- `[-]` **Divergent multi-tool copies**: silent rule drift across teammates.
- `[-]` **Secrets in prose**: never commit API keys, passwords, or internal IPs.
- `[-]` **Prose-only security**: never rely on "Please do not run `rm -rf`"
  instead of deterministic hooks, linters, and OS sandboxes.

## Offloading Matrix

| Rule Type | Wrong Home | Right Home |
| --- | --- | --- |
| Formatting / import order | `AGENTS.md` paragraphs | `ruff`, `dotnet format`, `eslint`, `prettier` |
| Security / command blocks | Natural-language warning | Fail-closed `PreToolUse` / `BeforeTool` hook (`exit 2`) |
| Secret / env leakage | Reminder note in `CLAUDE.md` | Secret scanner + hook env-var redaction |
| Budget regressions | Manual PR review | Automated byte-budget CI gate (`<= 24 KB`) |

Reserve `AGENTS.md` for judgment that linters cannot express: architectural
boundaries, preferred domain abstractions, ownership rules, and verified
commands.
