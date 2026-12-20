# Credentials, Container Reaping, Headless CI & Checkpoints

## External `0600` Credential Placement

**Never** place API keys, tokens, or CLI credential files inside bind-mounted
`/workspace` directories where a sandboxed agent can read, print, or commit
them.

- Store secrets in a host-side **`0600`** env-file **outside** `/workspace`.
- Inject only required variables via `docker run --rm --env-file /run/secrets/agent.env`.
- Mount source read-write only where needed; mount protected test harnesses
  read-only (`:ro`).
- Use `--network=none` or an external egress firewall allowlist for untrusted
  autonomous loops.

## `docker exec` Timeout Orphan-Process Trap

Host-side `timeout 120 docker exec {container} {cmd}` terminates only the
**host CLI client** -- the inner process keeps running and mutating
`/workspace`. Run one ephemeral container per iteration and reap explicitly on
timeout:

```sh
docker run --rm --name "run-$ID" --network=none \
  --env-file "$SAFE_EXT_ENV_0600" \
  -v "$PWD:/workspace" runner-image \
  timeout --kill-after=5s 285s agent-cmd --json
```

If using an existing container with `docker exec`, trap timeout exit `124` and
explicitly run `docker kill "$CID"` (or stop and recreate the container).

## Compound Shell Command Heuristic

Naive prefix allowlists (`pytest*`) allow chained attacks (`pytest; rm -rf ...`).
Parse shell AST operators (`|`, `&&`, `;`, `$(...)`, backticks) explicitly, and
prefer direct structured commands (`pytest --maxfail=3 -q`) over shell pipes.

## Headless Coding CLI Control Matrix

| Control | Claude Code (`claude -p`) | Codex CLI (`codex exec`) | Gemini CLI (`gemini -p`) | GitHub Copilot Agent |
| --- | --- | --- | --- | --- |
| Invocation | `claude -p "..."` | `codex exec "..."` | `gemini -p "..."` | Issue / PR mention |
| Structured Output | `--output-format json` / `stream-json` | `--json` / `--output-schema` | `--output-format json` / `stream-json` | Draft PR + session log |
| Sandbox / Perms | `--permission-mode`, `--allowedTools` | `--sandbox read-only\|workspace-write` | `--approval-mode` | Isolated Actions VM + egress firewall |
| Bounds / Hygiene | `--bare`, `--no-session-persistence`, `--max-turns`, `--max-budget-usd` | Ephemeral `exec` + CI `timeout-minutes` | Policy rules + CI `timeout-minutes` | Curated allowlist + human merge gate |

## Deterministic CI Exit-Code Contract (`0--5`)

Standardize exit codes so CI distinguishes retryable glitches from policy halts:

| Exit Code | Meaning | CI Action |
| ---: | --- | --- |
| `0` | Success (all checks passed) | Advance pipeline / open draft PR |
| `1` | Generic execution / tool error | Fail job; attach bounded logs |
| `2` | Invalid CLI args / configuration | Fail fast; do not retry |
| `3` | Circuit breaker `OPEN` | Halt and escalate for human triage |
| `4` | Permission / policy / protected-file denial | Alert owner; do not auto-retry |
| `5` | Timeout / budget cap exceeded | Surface partial diff; do not auto-merge |

Always document the chosen code mapping in your CI runner (note: some legacy
wrappers swap `3` and `4` between breaker open and permission denial; keep one
consistent contract per repository).

## Dual `Plan & Act` Mode Split & Shadow-Git Checkpoints

- **`Plan` mode (read-only)**: pair a stronger reasoning model to clarify
  contracts, edge cases, and minimal file lists. Zero edits.
- **`Act` mode (scoped writes)**: switch to a faster, lower-cost coding model
  to execute approved steps deterministically.
- **Shadow-Git Checkpoints**: keep workspace snapshots in a separate out-of-band
  Git directory (never polluting real branch history), offering three restore
  modes: *Files Only*, *Task Only*, or *Files & Task*.

## Checklist

- [+] Credentials stored in `0600` files strictly outside `/workspace`.
- [+] Container timeouts explicitly kill/recreate container to reap orphans.
- [+] Headless CI sets stateless flags, `--max-turns`, budget cap, and `timeout-minutes`.
- [+] Untrusted fork PRs never receive publishing secrets or cloud credentials.
