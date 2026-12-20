# Single-Source `AGENTS.md` & Provider Shims

Maintain **one** authoritative root `AGENTS.md` and route every other coding
agent harness back to it with a thin shim or path-scoped supplement. Never
maintain independent, diverging copies of the same rulebook.

## Provider Discovery & Interop Matrix

| Provider / Harness | Primary File | `AGENTS.md` Interop | Local Override |
| --- | --- | --- | --- |
| OpenAI Codex CLI | `AGENTS.md` (root to CWD concat) | Native open standard | `AGENTS.override.md` (gitignored) |
| Anthropic Claude Code | `CLAUDE.md` or `.claude/CLAUDE.md` | Fallback or `@AGENTS.md` import | `CLAUDE.local.md` (gitignored) |
| Google Antigravity / Gemini CLI | `GEMINI.md` / `AGENTS.md` | Hierarchical CWD to root walk + dedup | User config rules |
| GitHub Copilot | `.github/copilot-instructions.md` | Native nearest-file `AGENTS.md` | IDE/user instructions |
| Cursor | `AGENTS.md` + `.cursor/rules/*.mdc` | Native (legacy `.cursorrules` deprecated) | User Rules in IDE settings |

## OpenAI Codex: Root & Nested `AGENTS.md`

- Place exact, copy-pasteable build, lint, and single-test commands at the top
  so agents never guess flags.
- Place short nested `AGENTS.md` files inside monorepo subpackages whose build
  commands, conventions, or invariants differ from the root. Do not duplicate
  root rules inside nested files.
- Keep `AGENTS.override.md` strictly gitignored for personal/local machine
  overrides (local emulator ports, editor tweaks). Never commit overrides.

## Claude Code: `@AGENTS.md` & `.claude/rules/`

Point `CLAUDE.md` directly at root `AGENTS.md`:

```markdown
@AGENTS.md
```

Add only Claude-Code-specific tool directives underneath if strictly needed.
Offload domain/stack rules (SQL migrations, React conventions, security checks)
into path-scoped files under `.claude/rules/` with YAML `paths:` globs. Keep
personal developer tweaks in gitignored `CLAUDE.local.md`.

## Antigravity & Gemini CLI: `GEMINI.md` & `.agents/rules/`

- Keep `GEMINI.md` as a thin pointer/shim (`@AGENTS.md` or concise cross-link)
  with only Gemini/Antigravity-specific additions.
- Move language or framework standards into scoped files under `.agents/rules/`
  (`model_decision` vs `always_on`) or lazy-loaded `skills/{name}/SKILL.md`.
- Mirror `.gitignore` globs in `.geminiignore` to hide build outputs, archives,
  and sensitive files from context-loading tools. Remember: ignore files hide
  paths from `@` mentions and search tools, **not** from OS shell commands;
  pair them with hooks and OS sandboxes.

## GitHub Copilot: `copilot-instructions.md` & `applyTo`

- Keep `.github/copilot-instructions.md` ultra-concise and aligned with root
  `AGENTS.md`.
- Use `.github/instructions/*.instructions.md` with YAML frontmatter `applyTo`
  glob patterns (for example `applyTo: "**/*.cs"` or `applyTo: "src/**/*.py"`)
  so stack-specific guidance loads only for matching files.
- Avoid broad `applyTo: "**/*"` rules for long runbooks; offload those to lazy
  skills.

## Cursor: Migrating `.cursorrules` to `.cursor/rules/*.mdc`

- Replace monolithic legacy `.cursorrules` files with small, targeted `.mdc`
  rule files under `.cursor/rules/`.
- Set `alwaysApply: false` by default and restrict loading with explicit
  `globs` (for example `globs: ["apps/web/**/*.tsx"]`) and clear `description`
  fields.
- Reserve `alwaysApply: true` strictly for tiny repo-wide invariants mirrored
  from root `AGENTS.md`.

## Path-Scoped Rule Summary

| Provider | Scoped Rule Mechanism | Trigger |
| --- | --- | --- |
| Claude Code | `.claude/rules/*.md` | YAML `paths:` globs |
| Antigravity / Gemini CLI | `.agents/rules/*.md` + `rules.json` | `always_on` vs `model_decision` |
| GitHub Copilot | `.github/instructions/*.instructions.md` | `applyTo:` glob |
| Cursor | `.cursor/rules/*.mdc` | `alwaysApply`, `globs`, `description` |
| Cross-Provider | `skills/{name}/SKILL.md` (`agentskills.io`) | Description-triggered lazy load |

## Checklist

- [+] Root `AGENTS.md` holds canonical cross-tool rules.
- [+] `CLAUDE.md` imports `@AGENTS.md` instead of copying prose.
- [+] Monorepo nested `AGENTS.md` covers subpackage deltas only.
- [+] Local override files (`AGENTS.override.md`, `CLAUDE.local.md`) are gitignored.
- [-] Zero independent rule copies across `GEMINI.md`, `.cursorrules`, or Copilot files.
