# `AGENTS.md` Two-Pass Audit Rubric

## Severity Definitions

- **BLOCK**: Exposed secret/credential or committed local override leaking machine state.
- **CONCERNS**: Drift across provider files, instruction bloat (`>150L`/`24KB`), or missing verification commands.
- **INFO**: Minor formatting or command ordering improvements.

## Rules

1. **Rule 1 (`BLOCK`)**: Flag tokens/passwords in instruction files or security invariants lacking deterministic hook enforcement.
2. **Rule 2 (`BLOCK`)**: Flag tracked `AGENTS.override.md` or `CLAUDE.local.md`.
3. **Rule 3 (`CONCERNS`)**: Flag independent duplicated rules in `CLAUDE.md`, `GEMINI.md`, `.cursorrules`, or `copilot-instructions.md` instead of `@AGENTS.md` / thin shims.
4. **Rule 4 (`CONCERNS`)**: Flag files exceeding `150` lines or `24 KB`, directory tree dumps, or generic language tutorials.
5. **Rule 5 (`CONCERNS`)**: Flag missing exact single-test, build, or lint commands near the top.
