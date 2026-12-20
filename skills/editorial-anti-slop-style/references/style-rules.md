# Anti-Slop Voice Hygiene Rules & Examples (Pass 2)

## Contents

1. [Why Pass 2 Only (Two-Stage Protocol)](#1-why-pass-2-only-two-stage-protocol)
2. [Signal Categories](#2-signal-categories)
3. [Em-Dash Density Note (WP:AISIGNS)](#3-em-dash-density-note-wpaisigns)
4. [Before / After Example (.NET 10)](#4-before--after-example-net-10)
5. [Checker JSON Contract](#5-checker-json-contract)
6. [Manual Pass 2 Verification Checklist](#6-manual-pass-2-verification-checklist)

Source provenance: and.

## 1. Why Pass 2 Only (Two-Stage Protocol)

Stacking 40 negative prose bans into a complex `.NET` design prompt triggers
instruction decay (`(acc)^n`) and Pink Elephant echo (mentioning banned phrases
primes the model to emit them). Complete Stage A (correct code/facts) first,
then run `scripts/check_slop.py` and perform a quick Pass 2 diff check ensuring
no API names, caveats, or security disclaimers were removed.

## 2. Signal Categories

1. **Banned cliches / hype (`SLOP-CLICHE`)**: `delve`, `tapestry`, `pivotal`,
 `testament to`, `seamless`, `game-changing`, `groundbreaking`, `realm`,
 `robust` (when unsupported by metrics), `underscore`, `showcase`,
 `elevate`, `unlock`, `ever-evolving`.
2. **Throat-clearing & fake wrap-ups (`SLOP-OPENER`)**: `"In today's
 fast-paced"`, `"In conclusion, this"`, `"It is worth noting that"`,
 `"It is important to note that"`, `"Let's dive in"`.
3. **Negative parallelisms (`SLOP-PARALLEL`)**: `"not only X, but also Y"`
 overuse, `"not merely X, but Y"`, `"isn't just X -- it's Y"`.
4. **Hedging stacks (`SLOP-HEDGE`)**: `"may potentially"`, `"might possibly"`,
 `"could arguably"`, `"generally tends to"`, `"somewhat very"`.
5. **Em-dash density (`SLOP-EMDASH`)**: Excessive Unicode em-dash or `--`
 interruption density exceeding threshold per 1,000 prose words.

## 3. Em-Dash Density Note (`WP:AISIGNS`)

Community guidance (`WP:AISIGNS`) notes that banning every single em-dash is
dated; newer models emit fewer em-dashes while keeping formulaic structure and
inflation. Flag high density (`> 6` per 1,000 words) rather than zero-tolerance.

## 4. Before / After Example (.NET 10)

- `[-]` Before:
 *"In today's fast-paced cloud landscape, DapperAOT is not merely a micro-ORM, but a pivotal, game-changing paradigm that seamlessly unlocks blazing-fast, rock-solid database performance."*
- `[+]` After:
 *"DapperAOT generates parameterized `DbCommand` code at compile time, removing classic Dapper's runtime IL emit so queries work under Native AOT."*

## 5. Checker JSON Contract

```json
{
  "target": "guides/release-notes.md",
  "files_checked": 1,
  "finding_count": 2,
  "metrics": {
    "total_words": 420,
    "em_dash_count": 1,
    "em_dash_per_1k_words": 2.38,
    "max_em_dash_per_1k_words": 6.0
  },
  "findings": [
    {
      "rule": "SLOP-CLICHE",
      "severity": "warning",
      "file": "guides/release-notes.md",
      "line": 12,
      "message": "Avoid hype/cliche term 'seamless'.",
      "excerpt": "Provides a seamless migration path."
    }
  ]
}
```

## 6. Manual Pass 2 Verification Checklist

- [ ] Code blocks, identifiers, and `.NET 8/9/10` version facts are unchanged.
- [ ] Security caveats, licensing notes, and failure modes remain intact.
- [ ] Rule-of-three padding lists are trimmed to real items only.
- [ ] Every remaining claim cites a concrete mechanism, limit, or measurement.
