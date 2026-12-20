# Controlled Technical English Rules (`ASD-STE100` Issue 9 Principles)

## Contents

1. [Sentence Length & Scope](#1-sentence-length--scope)
2. [Active Imperative Procedures](#2-active-imperative-procedures)
3. [One Word, One Meaning](#3-one-word-one-meaning)
4. [Before / After Examples (.NET 8--10)](#4-before--after-examples-net-8--10)
5. [Checker JSON Contract](#5-checker-json-contract)
6. [Copyright & Licensing Note](#6-copyright--licensing-note)

Source provenance: and.

## 1. Sentence Length & Scope

Issue 9 (January 2025) frames `ASD-STE100` as an international standard for
clear technical documentation. Apply these structural caps to procedures,
incident runbooks, safety warnings, and `SKILL.md` instructions:

- **Procedural sentences** (steps, commands, instructions): max **20 words**.
- **Descriptive sentences** (context, warnings, summaries): max **25 words**.
- **Paragraphs**: aim for 1 topic and 6 sentences or fewer.

## 2. Active Imperative Procedures

- Start each step with a clear imperative verb (`Run`, `Open`, `Set`, `Check`).
- Keep one instruction per numbered item. Split compound `and then` commands.
- Put conditions *before* commands: *"If the build fails, inspect the log."*
- Replace passive constructions (*"The token must be rotated"*) with active
 actors (*"Rotate the token before expiry."*).

## 3. One Word, One Meaning

Pick one approved project term for each concept and keep it unchanged across
the document. Do not rotate between `select`, `choose`, `pick`, and `opt for`
in the same runbook.

Avoid ambiguous modal words (`might`, `could`, `maybe`, `appropriately`,
`properly`). Pair normative rules with uppercase `RFC 2119` keywords (`MUST`,
`SHOULD`, `MAY`) when writing specifications.

## 4. Before / After Examples (.NET 8--10)

**Example 1 -- HttpClient Resilience**

- `[-]` Before (34 words, passive, vague):
 *"Before deployment is initiated, it should be ensured that transient fault handling has been properly configured by setting up resilience handlers on your HTTP client instances to prevent cascading failures during outages."*
- `[+]` After (11 words + 9 words, active, imperative):
 *"1. Register `AddStandardResilienceHandler` on each typed `HttpClient` before deployment.*
 *2. Verify retry limits and timeouts in staging tests."*

**Example 2 -- Native AOT Warning Check**

- `[-]` Before (28 words, passive, filler):
 *"In order to make sure that AOT compatibility is maintained, developers should endeavor to inspect trim warnings that may possibly be emitted during the publish process."*
- `[+]` After (10 words, active, concrete):
 *"Run `dotnet publish` and fix every `IL2026` or `IL3050` warning."*

## 5. Checker JSON Contract

`scripts/check_ste100.py` inspects Markdown prose (skipping YAML frontmatter,
fenced code blocks, HTML comments, and table separator rows) and emits JSON:

```json
{
  "target": "path/to/doc.md",
  "mode": "procedural",
  "limits": { "max_words": 20 },
  "files_checked": 1,
  "finding_count": 1,
  "findings": [
    {
      "rule": "STE-LEN",
      "severity": "warning",
      "file": "path/to/doc.md",
      "line": 14,
      "word_count": 28,
      "message": "Sentence has 28 words (max 20 in procedural mode).",
      "excerpt": "Before deployment is initiated..."
    }
  ]
}
```

Rule IDs:
- `STE-LEN`: Sentence exceeds `max_words` (`20` procedural, `25` descriptive).
- `STE-PASSIVE`: Passive-voice heuristic (`be`-verb + past participle).
- `STE-VAGUE`: Vague/wordy substitute (`utilize`, `leverage`, `properly`, etc.).

## 6. Copyright & Licensing Note

The full `ASD-STE100` controlled dictionary belongs to ASD/STEMG. This skill
implements only public structural heuristics (sentence length, active voice,
and plain vague-word flags). Register directly at `https://www.asd-ste100.org`
if your organization requires the official dictionary.
