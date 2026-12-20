# docs/ -- Documentation Site

Astro Starlight. Independent from the Gradle build and managed with `pnpm`.

```bash
pnpm install
pnpm astro dev --background   # Dev server; manage with `pnpm astro dev status` / `logs` / `stop`
pnpm build                    # Outputs to dist/; fails on broken internal links
```

To preview the API reference locally as well, run `./gradlew generateApiDocs`
from the repository root first (outputs Dokka HTML into `public/api-docs/`,
which is gitignored).

## Layout

| Path | Contents |
|---|---|
| `astro.config.mjs` | Site config: `site` / `base` (GitHub Pages URL), locales, sidebar |
| `src/content/docs/**` | English pages (root locale) |
| `src/content/docs/ja/**` | Japanese pages placed at the **same relative path** as English |
| `public/api-docs/` | Dokka output (generated; do not commit) |
| `public/ja/api-docs/index.html` | Redirect from `/ja/api-docs/` in the Japanese sidebar to the single English API docs |

Deployment is handled by `.github/workflows/docs.yml` (Dokka -> `pnpm build` -> GitHub Pages).

## Established Decisions

- **Humans write prose.** Agents may wire up sidebar entries and create empty
 stub pages (frontmatter and TODOs), and write prose only when asked.
- **Manual sidebar.** Do not use `autogenerate`; humans control ordering. When
 adding a page, add both the English `label` and `translations.ja` to
 `sidebar` in `astro.config.mjs`.
- **Update en/ja together** (`.claude/rules/markdown.md`). Even if the
 translation is not ready yet, create the page in both locales.
- **Exclude `index` from the sidebar.** Users reach it via the site title.
- **Broken links fail the build** (`starlight-links-validator`). Only publish
 links to pages that exist.
- **Write in-page links as absolute paths including `base`**
 (`/<repo>/guides/basic-usage/`, and `/<repo>/ja/...` for Japanese). Relative
 links are rejected by the validator.
- **Do not prefix sidebar `link` values with `base`.** Starlight prepends it
 automatically; including it produces `/<repo>/<repo>/...`.
- **`/api-docs/` is excluded from link validation** (`exclude` in
 `astro.config.mjs`), since it is generated outside Starlight.
<!-- @bootup:if integration-test -->
- **Keep code examples compilable.** Whenever possible, quote and link to code
 in `integrationTest/`.
<!-- @bootup:end -->
<!-- @bootup:if !integration-test -->
- **Keep code examples compilable.** Whenever possible, quote and link to test
 code.
<!-- @bootup:end -->
 Because docs are not compiled in CI, unreferenced examples drift and rot.
- After changing user-facing public APIs, check whether Installation / Guides
 examples are outdated.

## Changing the Public URL

- When publishing to a `<owner>.github.io` user site or a custom domain, remove
 `base` from `astro.config.mjs` and strip `/<repo>` from in-page links,
 `public/ja/api-docs/index.html`, and hero `link` entries.
- Update the Docs links in README (en/ja) to match.

## Lockfile

Commit `pnpm-lock.yaml`. Because CI runs `pnpm install --frozen-lockfile`, run
`pnpm install` whenever `package.json` changes and commit the updated lockfile.
