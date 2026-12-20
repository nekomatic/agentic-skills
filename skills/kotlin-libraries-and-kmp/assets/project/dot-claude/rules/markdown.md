---
paths:
 - "**/*.md"
 - "**/*.mdx"
---

# Markdown en/ja Synchronization

User-facing documentation is maintained in both English and Japanese. Whenever
you edit one, **update the other in the same change**. Deferring translation
almost always leaves the two versions out of sync.

| English (Canonical) | Japanese |
|---|---|
| `README.md` | `README.ja.md` |
<!-- @bootup:if docs-site -->
| `docs/src/content/docs/**/*.mdx` | `docs/src/content/docs/ja/**/*.mdx` (same relative path) |
| `docs/astro.config.mjs` sidebar `label` | `translations.ja` on the same entry |
<!-- @bootup:end -->

- English is the source of truth. If the two diverge, align to English.
- Keep code examples, commands, and version strings identical across both
 (translate prose and comments only).
- When changing headings, update the anchor links in `**Contents:**` lines as
 well.
- Do not create pages that exist in only one locale. Even if translation is
 pending, create the page and sidebar entry in both locales.

## Excluded (Single Language Only)

<!-- @bootup:if docs-site -->
- `CLAUDE.md`, `docs/CLAUDE.md`, `.claude/**` -- for AI agents; do not translate
<!-- @bootup:end -->
<!-- @bootup:if !docs-site -->
- `CLAUDE.md`, `.claude/**` -- for AI agents; do not translate
<!-- @bootup:end -->
- `.local/**` -- working notes; do not commit
<!-- @bootup:if docs-site -->
- `*.api` and generated output (`docs/public/api-docs/**`)
<!-- @bootup:end -->
<!-- @bootup:if !docs-site -->
- `*.api` and generated output
<!-- @bootup:end -->
