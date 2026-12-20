# Distribution, Marketplaces, Collisions & Legacy Migration

Move plugins from local prototypes to reliable team distribution without
state-file corruption, namespace collisions, or floating supply-chain drift.

## Marketplace & Git Registry Distribution

- Publish Claude Code team catalogs via **`.claude-plugin/marketplace.json`**
  listing curated plugins with explicit source paths/repos and versions.
- For Gemini CLI, Cursor, and Antigravity, distribute via pinned Git
  registries or official provider marketplaces.
- **Pin immutable tags or commit SHAs** whenever referencing external plugins
  in CI or shared team configs so upstream edits cannot silently alter hook
  commands or MCP servers.

## Preflight Name-Collision Checks

Before cutting a release tag or adding a plugin to a marketplace:

1. Check installed plugin `name` values and directory slugs for duplicates.
2. Check skill names, slash commands, subagent names, and MCP server IDs
   against existing team bundles.
3. Namespace internal plugins consistently (for example `team-scope-feature`).

## Local Development vs. Marketplace Cache Separation

- Keep local development plugins strictly separate from published marketplace
  caches so edits never corrupt cached releases and updates never clobber
  in-progress local work.
- Test installs from a clean directory or sandbox profile before tagging.

## Official Migration & State Integrity

- Use official provider migrators (such as `/migrate-agent-settings`) to import
  legacy workspace settings instead of manually rewriting paths and manifests.
- **Anti-pattern**: never hand-edit global IDE runtime plugin state JSON files
  to force-enable, disable, or reorder plugins. Always toggle plugins via the
  official Plugins Manager UI or CLI.

## Checklist

- [+] Team catalog published via `marketplace.json` or pinned Git registry.
- [+] External plugin references pinned to immutable tags or commit SHAs.
- [+] Preflight collision check passed across plugins, skills, commands, and MCP IDs.
- [+] Local dev plugins separated from published marketplace caches.
- [+] Official CLI/UI enablement and `/migrate-agent-settings` used (zero state JSON edits).
