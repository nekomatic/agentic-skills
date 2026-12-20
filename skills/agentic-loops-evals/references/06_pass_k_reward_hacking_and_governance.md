# `pass@k` vs `pass^k`, Reward Hacking & Eval Governance

## `pass@k` Capability vs. `pass^k` Production Consistency

- **`pass@k`**: probability of **at least 1 success** in `k` independent trials
  (`1 - (1 - p)^k`). Measures assistive capability where a human picks the best
  draft.
- **`pass^k`**: probability that **all `k` consecutive trials succeed**
  (`p^k`). Measures production reliability for unattended autonomous workflows.

| Per-Trial `p` | `pass@3` (Assistive) | `pass^3` (Autonomous) | `pass@5` (Assistive) | `pass^5` (Autonomous) |
| ---: | ---: | ---: | ---: | ---: |
| `0.50` | `87.5%` | `12.5%` | `96.9%` | `3.1%` |
| `0.75` | `98.4%` | `42.2%` | `99.9%` | `23.7%` |
| `0.90` | `99.9%` | `72.9%` | `100.0%` | `59.0%` |
| `0.98` | `100.0%` | `94.1%` | `100.0%` | `90.4%` |

```python
import math


def report_pass_metrics(successes: int, trials: int, k: int) -> dict[str, float]:
    if trials <= 0 or not (0 <= successes <= trials) or not (1 <= k <= trials):
        raise ValueError("Require 1 <= k <= trials and 0 <= successes <= trials.")
    p = successes / trials
    unbiased_pass_at_k = 1.0 - (math.comb(trials - successes, k) / math.comb(trials, k))
    return {
        "p_hat": round(p, 4),
        f"pass@{k}": round(unbiased_pass_at_k, 4),
        f"pass^{k}": round(p ** k, 4),
    }
```

Never gate autonomous production CI on `pass@k` alone or claim a fix from a
single lucky `n = 1` run.

## Reward-Hacking & Test-Tampering Defenses

| Exploit (`[-]`) | Structural Defense |
| --- | --- |
| Deleting/weakening failing tests or assertions | Read-only test mounts (`:ro`) + hidden post-exit holdouts |
| Skip/ignore injections (`@pytest.mark.skip`, `[Ignore]`, `it.skip`) | Deterministic diff-delta scanner on added lines (`+`) |
| Warning/lint silencing (`#pragma warning disable`, `# type: ignore`, `eslint-disable`) | Diff-delta gate blocking suppressions without approval |
| Hardcoding outputs or early `exit 0` | Hidden holdout cases + semantic invariant assertions |
| Editing CI workflows, hooks, or grader configs | Protected-file hash check (`file_protection`) |

Escalate tripped diff-delta rules to a human rather than auto-retrying.

## Cost, Token, Latency Governance & Redacted Tracing

- Track four dimensions per run: input/output/cached tokens, USD cost per task
  (`cost / pass`), turn/tool-call count, and `p50`/`p95` latency.
- Route high-fan-out extraction to fast, lower-cost models; reserve frontier
  reasoning models for architecture, ambiguous debugging, and judge
  calibration. Keep static prompt prefixes stable for prompt caching.
- **Privacy-safe telemetry**: emit metadata only (task ID, model, tokens, tool
  names, pass/fail, latency, trace ID). Keep raw prompts, PII, and secrets
  redacted by default.

## Code Slop vs. Prose Slop & Verifier Separation

- **Code slop** (skipped tests, lint suppressions, empty catches, sleep hacks)
  is caught by deterministic diff scanners and read-only test harnesses.
- **Prose slop** (filler, buzzwords, broken links, encoding drift) is caught by
  concise style rubrics and automated link/encoding validators.
- **Author != Verifier**: assign an independent read-only verifier (read, grep,
  glob, deterministic validators only) to inspect disk state and pair every
  `[+]` claim with fresh observed command output.

## Checklist

- [+] Dashboards report `p_hat`, `pass@k`, and `pass^k` together (`n >= 5--10` on borderline suites).
- [+] Hidden holdouts and diff-delta scanners block test tampering and suppressions.
- [+] Hard turn, USD cost, and latency caps enforced on automated runs.
- [+] Telemetry redacts raw prompts, PII, and secrets by default.
