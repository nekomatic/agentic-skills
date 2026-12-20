# 04. `Microsoft` vs. `Google` Developer Style Selector & `Vale`

## Contents

- [1. Official Public Guides](#1-official-public-guides)
- [2. Side-by-Side Comparison & Mutual Exclusion](#2-side-by-side-comparison--mutual-exclusion)
- [3. C# Formatting Alignment](#3-c-formatting-alignment)
- [4. Layer 1 CI Commands & Checklist](#4-layer-1-ci-commands--checklist)

## 1. Official Public Guides

- **Microsoft Writing Style Guide**: `https://learn.microsoft.com/en-us/style-guide/welcome/`
- **Google Developer Documentation Style Guide**: `https://developers.google.com/style`
- **GitLab Docs-as-Code Benchmark**: `https://docs.gitlab.com/ee/development/documentation/styleguide/`
- **Vale Prose Linter** (`MIT`): `https://vale.sh`

## 2. Side-by-Side Comparison & Mutual Exclusion

`Microsoft` and `Google` overlap ~80% yet diverge on subtle verbs, casing, and
formatting tokens. Enabling both `Vale` packages on the same glob generates
contradictory CI warnings on identical sentences. Pick **EXACTLY ONE**.

| Feature | `Microsoft` Writing Style Guide | `Google` Dev Docs Style Guide |
| --- | --- | --- |
| Best fit | `.NET 8--10`, ASP.NET Core, Azure docs | Cross-language APIs, CLI, cloud SDKs |
| Voice / tone | Warm, crisp, second person, active | Direct, neutral, second person, present tense |
| Headings | Sentence case | Sentence case |
| Serial comma | Required | Required |
| C# code formatting | `dotnet/runtime` 4-space Allman braces | Google C# 2-space K&R braces (do NOT mix) |
| `Vale` package | `Microsoft` | `Google` |

## 3. C# Formatting Alignment

Mirror your prose choice in `.editorconfig`:

- `dotnet/runtime` / Microsoft FDG: 4-space indent, Allman braces, `_`/`s_`/`t_`
  field prefixes.
- Google C# Style: 2-space indent, K&R same-line braces, 100-column limit.

## 4. Layer 1 CI Commands & Checklist

- Run `Vale`: `vale <target_dir>/`
- Run `markdownlint` (never `npm`): `npx markdownlint-cli2 "<target_dir>/**/*.md"`
- Before/after example:
  - `[-]` *"You should probably utilize `.AddValidation` in order to perform
    validation of your incoming payloads."*
  - `[+]` *"Call `builder.Services.AddValidation` to validate incoming Minimal
    API payloads automatically in .NET 10."*

Checklist:

- `[ ]` `.vale.ini` enables `Microsoft` **OR** `Google` (never both).
- `[ ]` Headings use sentence case consistently.
- `[ ]` Link text describes the destination (zero `"click here"`).
- `[ ]` `.editorconfig` enforces one matching C# brace/indent style.
- `[ ]` Mechanical checks run via `Vale` + `npx markdownlint-cli2`.
