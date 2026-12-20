# Agentic Harness Hygiene Gate Rules (Stack-Agnostic)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `AGH001` | `WARN` | `AGENTS.md`, `CLAUDE.md`, `GEMINI.md`, or `copilot-instructions.md` exceeds `maxInstructionBytes` (default `24576` bytes / 24 KB) | Inflates always-on context, accelerates context rot, and crowds out task signal | Trim root rules to high-signal invariants and move deep guides to on-demand pointers |
| `AGH002` | `ERROR` | `danger-full-access` configured in `.toml`/`.json`/`.jsonc`/`.yaml`/`.yml` | Removes OS filesystem and network containment against hallucinated or injected commands | Use `read-only` or `workspace-write`; restrict full access strictly to disposable VMs/containers |
| `AGH003` | `ERROR` | `network_access` set to `true` in sandbox config | Permits silent data exfiltration and arbitrary external downloads from sandboxed runs | Default `network_access = false`; allowlist only required egress hosts externally |
| `AGH004` | `ERROR` | Mandatory hook/extension (`optional: false` or security/policy hook) configured with fail-open semantics (`fail_open: true`, `failClosed: false`, `continue_on_error: true`, or warn-and-continue) | Parse errors or crashes silently bypass mandatory policy and security gates | Make mandatory security/policy hooks fail closed (`exit 2` or `failClosed: true`) |
| `AGH005` | `WARN` | Hook entry for `PreToolUse`, `BeforeTool`, `PostToolUse`, `AfterTool`, or `PermissionRequest` omits `matcher` or uses wildcard `"*"` / `".*"` | Runs hooks unnecessarily on every event, increasing latency and failure surface | Scope `matcher` to targeted tool regexes (e.g., `"write_file|replace"`) |
| `AGH006` | `ERROR` | Unredacted env-var inheritance (`inherit_env: true`, `env_redaction: false`, `redact_env: false`, `forward_env: "*"`, `pass_env: ["*"]`) or direct forwarding of secret-named vars (`API_KEY`, `TOKEN`, `SECRET`, `PASSWORD`) in hook/MCP configs | Compromised or third-party hooks can exfiltrate invoking-user credentials silently | Enable env-var redaction and pass only an explicit minimal non-secret allowlist |
| `AGH007` | `ERROR` | Hook shell script parses JSON `stdout`/`stdin` via `grep`/`awk`/`sed` or writes unredirected diagnostic `echo` lines to `stdout` | Pollutes JSON output or breaks parsing, causing fail-open harnesses to allow blocked actions | Parse with `jq` or Python `json`; emit strictly JSON on `stdout` and logs on `stderr` (`>&2`) |
| `AGH008` | `WARN` | Disabled folder-trust gate (`trusted_folders: false`, `auto_trust: true`, `skip_trust: true`), overly broad `writable_roots` (`/`, `C:\`, `~`, `$HOME`, `..`), or `workspace-write` without explicit `writable_roots` | Auto-executes untrusted repo hooks/MCP configs or grants host-wide write scope | Enable folder trust explicitly and declare minimal `writable_roots: []` |

## Configuration Options

`assets/agentic-harness-gate-config.json` supports:

- `maxInstructionBytes`: Integer byte ceiling for `AGH001` (default `24576`).
- `disabledRules`: Array of rule IDs (keep empty by default).

## Notes

- Scanner never executes hook commands, shells, or agent CLIs.
- Pure comment lines (`#` / `//`) in TOML, YAML, and shell scripts are skipped for line-level regex rules to reduce false positives.
- `AGH001` checks exact UTF-8 byte size on disk, matching provider always-on rule ceilings.
