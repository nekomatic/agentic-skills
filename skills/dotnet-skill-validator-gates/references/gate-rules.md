# Agent Skills Validator Gate Rules

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Category | Check | Remediation |
| --- | --- | --- | --- | --- |
| `SKL001` | `ERROR` | Best Practice/Anti-Pattern | Valid YAML frontmatter using only the 6 canonical `agentskills.io` keys | Allowed: `name`, `description`, `license`, `allowed-tools`, `metadata`, `compatibility` |
| `SKL002` | `ERROR` | Best Practice | `name` matches directory & kebab-case `<=64` chars | Rename folder or `name` to match |
| `SKL003` | `ERROR` | Best Practice | `description <=1,024` chars with `USE FOR:` + `DO NOT USE FOR:` | Tighten summary and add explicit exclusions |
| `SKL004` | `ERROR` | Anti-Pattern | Zero `<...>` XML tags in YAML frontmatter | Spell generics in words (`Span`, `Channel`, `HttpClient`) |
| `SKL005` | `ERROR` | Best Practice | `SKILL.md <= 300` lines | Move deep content into 1-hop `references/*.md` |
| `SKL006` | `ERROR` | Best Practice | `references/*.md > 150` lines require `## Contents` ToC | Add section-jump Table of Contents or split file |
| `SKL007` | `ERROR` | Best Practice | Zero `../` link escapes inside skill dir | Flatten links to 1-hop forward slashes |
| `SKL008` | `ERROR` | Best Practice | Zero broken relative links | Fix target path |
| `SKL009` | `ERROR` | Best Practice | `SKILL.md` MUST be UTF-8 without BOM (`---` at byte `0`); other `.md` files require UTF-8 with BOM | Strip BOM from `SKILL.md`; save `references/*.md` and `examples/README.md` as UTF-8 with BOM |
| `SKL010` | `ERROR` | Best Practice | Printable ASCII only (`NonASCII=0`, `BadCtrl=0`) | Normalize non-ASCII punctuation to ASCII |
| `SKL011` | `ERROR` | Best Practice | Balanced column-0 triple-backtick fences | Close unmatched code fence |
| `SKL012` | `ERROR` | Best Practice | Zero `.NET 11` target monikers | Cap all deliverable skills at `.NET <= 10` |
| `SKL013` | `WARN` | Best Practice | Same-`(scope, role)` & cross-scope description keyword overlap `<50%` | Sharpen discriminators & mirror `DO NOT USE FOR:` |
| `SKL014` | `ERROR` | Best Practice | Zero `bin/`/`obj/`/`__pycache__`/`.exe`/`.dll`/`.pdb`/`.nupkg` artifacts; `examples/README.md` required when `examples/` present | Strip build artifacts and index examples cleanly |

## Domain Allowlist

Check external URLs manually or via extension against `assets/known-domains.txt`.
