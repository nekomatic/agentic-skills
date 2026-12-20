# Anti-Slop Prose Audit Rubric (`WP:AISIGNS` / `avoid-ai-writing`)

Distilled from cross-source engineering best practices and official documentation.

## Contents

- [1. Anti-Slop Rule Catalog (`ASLOP-01`--`ASLOP-07`)](#1-anti-slop-rule-catalog-aslop-01--aslop-07)
- [2. Minimal Before -> After Examples (`.NET <= 10` Docs)](#2-minimal-before---after-examples-net--10-docs)
- [3. Scope Exclusions (Do Not Flag)](#3-scope-exclusions-do-not-flag)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. Anti-Slop Rule Catalog (`ASLOP-01`--`ASLOP-07`)

| Rule ID | Severity | Pattern | Signal Examples | Replacement Principle |
| --- | --- | --- | --- | --- |
| `ASLOP-01` | `CONCERNS` | Promotional hype / AI buzzwords | `"delve"`, `"rich tapestry"`, `"pivotal moment"`, `"stands as a testament"`, `"seamless"`, `"unlock"`, `"leverage"`, `"utilize"`, `"underscore"` | Use plain concrete verbs (`use`, `call`, `reduce`, `prevent`) |
| `ASLOP-02` | `CONCERNS` | Negative parallelism / manufactured contrast | `"It is not merely X, but a transformative Y"`, `"Not just a linter -- it is a guardian"` | Delete the strawman `not X`; state directly what it does |
| `ASLOP-03` | `CONCERNS` | Throat-clearing openers | `"In today's rapidly evolving cloud landscape"`, `"It is important to note that"`, `"Let's dive in"` | Start directly with the instruction, fact, or problem |
| `ASLOP-04` | `CONCERNS` | Formulaic wrap-up summaries | `"In conclusion, this highlights..."`, `"Overall, adopting X ensures..."` | Remove recap fluff; end on actionable checklist or link |
| `ASLOP-05` | `CONCERNS` | Mechanical rule-of-three padding | `"fast, reliable, and scalable"`, `"clean, modular, and maintainable"` (when unbacked) | List only specific verified properties with evidence |
| `ASLOP-06` | `BLOCK` | Unsubstantiated superlatives replacing specs/facts | `"blazing-fast"`, `"rock-solid security"`, `"military-grade"`, `"should seamlessly handle errors"` | Replace with concrete mechanism, bound, or `EARS`/`RFC 2119` clause |
| `ASLOP-07` | `INFO` | Flat cadence / dense em-dash chaining (`WP:AISIGNS` historical tell) | 3+ parenthetical em-dashes in a short paragraph (note: modern models reduced em-dashes, so treat as secondary cadence signal) | Split long sentences; vary length naturally |

## 2. Minimal Before -> After Examples (`.NET <= 10` Docs)

```diff
- In today's fast-paced cloud landscape, DapperAOT is not merely a micro-ORM,
- but a pivotal, game-changing tool that seamlessly unlocks blazing-fast,
- rock-solid database performance.
+ DapperAOT generates parameterized DbCommand code at compile time, removing
+ classic Dapper's runtime IL emit so queries work under Native AOT.
```

```diff
- It is important to note that developers should leverage bounded channels
- to ensure seamless, reliable, and robust backpressure handling.
+ Use Channel.CreateBounded with an explicit capacity and FullMode so slow
+ consumers cannot exhaust process memory.
```

## 3. Scope Exclusions (Do Not Flag)

- Fenced code blocks (`csharp`, `json`, `yaml`, `diff`, `pwsh`) and exact CLI output.
- Direct verbatim quotes from external specs or error messages.
- Technical terms used with literal meaning (`"underscore character '_'"`, `"seamless failover"` only if backed by defined SLA/test metric).
- Normative keywords (`MUST`, `SHOULD`, `MAY`) inside `RFC 2119` specifications or `EARS` templates.
- Necessary technical enumerations that legitimately have three items (e.g., `".NET 8, .NET 9, and .NET 10"`).

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm NO technical fact, `.NET <= 10` version cap, `file:line`, error code, or security warning is dropped in the proposed rewrite.
- `[ ]` Confirm em-dash notes are marked `INFO` only unless paired with flat repetitive sentence structure.
- `[ ]` Confirm you did NOT edit files on disk or execute any scripts (`doc style anti slop` owns the optional Python `check_slop.py` linter).
- `[ ]` Confirm the text is genuinely prose/comments (not generated API docs, identifiers, or code literals).
