# Plugin Security: Hooks, MCP Trust Boundaries & Installers

Installing a plugin grants third-party definitions hook execution, MCP tool
access, and standing prompt influence. Treat every external bundle as
untrusted code until inspected.

## Explicit Hook Matchers

- Always declare an explicit, narrow tool regex `matcher` on every hook entry
  in `hooks.json` / `hooks/hooks.json`.
- **Never** omit `matcher` or use wildcard `"*"` / `".*"`.
- Run slow checks once on `Stop` / `AfterAgent` rather than on every file write
  or model event.

## Environment-Variable Redaction & Secret Hygiene

- Hooks and MCP subprocesses inherit host environment variables unless
  redacted. Configure explicit allowlists of non-secret variables only.
- **Never** set `inherit_env: true`, `env_redaction: false`, or forward
  secret-named variables (`API_KEY`, `TOKEN`, `SECRET`, `PASSWORD`) blindly
  into plugin hooks or MCP configs.
- **Never** commit literal secrets, tokens, or private keys in plugin JSON,
  YAML, Markdown, or script files.

## Safe JSON Handling & Remote Installer Ban

- Parse hook JSON payloads with real JSON libraries (`jq` or Python `json`),
  never brittle `grep`, `awk`, or `sed` string scraping.
- Emit strictly valid JSON on hook `stdout` and diagnostic logs on `stderr`.
- **Ban remote unverified installers**: never ship `curl ... | sh`,
  `wget ... | bash`, or PowerShell `iex (irm ...)` inside plugin scripts,
  hooks, or manifests. Replace with pinned, checksum-verified local or package
  installs.

## MCP Trust Boundaries

- Scope each MCP server to minimal capabilities and explicit workspace roots.
- Default destructive or external-network MCP tools to human confirmation
  rather than silent auto-approval.
- Pin MCP package versions or commit SHAs instead of floating `@latest` tags
  when distributing team-wide bundles.

## Checklist

- [+] Every hook defines an explicit narrow `matcher` (zero wildcard/empty).
- [+] Env-var redaction enabled; zero literal secrets in plugin files.
- [+] Zero `curl | sh`, `wget | bash`, or `iex (irm ...)` installers.
- [+] MCP servers scoped to least privilege with pinned versions.
