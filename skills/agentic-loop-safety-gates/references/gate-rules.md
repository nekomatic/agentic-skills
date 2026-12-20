# Agentic Loop Safety Gate Rules (Stack-Agnostic)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `AGL001` | `ERROR` | `CB_AUTO_RESET` set to `true` / `1` / `yes` | Defeats circuit-breaker cooldowns, enabling runaway spend and blind stagnation loops | Keep `CB_AUTO_RESET=false`; halt in `OPEN` state with exit code `3` and require human review |
| `AGL002` | `ERROR` | `--dangerously-skip-permissions`, `--yolo`, `approval_mode: yolo`, or `auto_approve: true` without container/OS sandbox keywords in the same file | Grants unbounded host execution with full blast radius on credentials and files | Isolate elevated runs inside ephemeral `--rm` containers/VMs with egress allowlists and checkpoints |
| `AGL003` | `WARN` | Headless CLI invocation (`claude -p`, `codex exec`, `gemini -p`) or infinite loop (`while true`, `for `) calling an agent CLI without `--max-turns`, `--max-budget-usd`, `max_iterations`, or `timeout-minutes` | Allows stuck runs to burn unbounded tokens and hang CI runners indefinitely | Set explicit turn, budget, iteration, and wall-clock timeout caps plus exit codes `0--5` |
| `AGL004` | `ERROR` | `docker exec` / `podman exec` without explicit timeout or container stop/kill/restart/rm reap guard | Host timeout kills only the CLI client, leaving orphaned processes mutating `/workspace` | Wrap exec calls in a timeout handler that stops, kills, or recreates the container on expiry |
| `AGL005` | `ERROR` | Credential/secret file paths inside `/workspace` (`.env`, `.ssh`, `.aws`, `credentials`, `secrets`, `id_rsa`, `token`) or bind-mounts mapping host secrets into `/workspace` | Sandboxed agents or prompt-injected code can read, print, or commit secrets directly | Load API keys from `0600` env-files strictly outside bind-mounted `/workspace` |
| `AGL006` | `ERROR` | `requires_approval` assigned from non-constant model/tool/response output | Model-classified risk is non-deterministic and bypassable via prompt injection | Enforce approvals externally via deterministic OS sandboxes, allowlists, and hooks |
| `AGL007` | `WARN` | Eval config (`promptfoo*`, `*eval*`, or rubric file) missing `pass^k`/`repeat` consistency metric, transcript output capture, or `read-only` sandbox on `agent-rubric` | Reporting only `pass@k` hides flakiness; unread transcripts mask reward hacking; writable `agent-rubric` invites injection | Add `repeat`/`pass^k`, capture transcripts (`outputPath`/`writeLatestResults`), and enforce `sandbox_mode: read-only` |
| `AGL008` | `WARN` | Appending to or parsing `.jsonl` streams without a size/rotation/byte cap guard (e.g., `1048576` / `1 MiB`) | Unbounded or truncated JSONL streams OOM or stall loop controllers | Rotate/truncate JSONL logs and cap stream parsing at `1 MiB` before invoking JSON tools |

## Configuration Options

`assets/agentic-loop-gate-config.json` supports:

- `maxJsonlBytes`: Reference byte cap documented for loop teams (default `1048576`).
- `defaultMaxIterations`: Reference iteration ceiling (default `10`).
- `disabledRules`: Array of rule IDs (keep empty by default).

## Notes

- Scanner is strictly static and never executes Docker, loop controllers, or evaluation suites.
- Pure comment lines (`#` / `//`) in shell, YAML, TOML, Python, JS/TS, and C# files are skipped for line-level regex matching.
