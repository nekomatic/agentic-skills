"""Stdlib helpers for atomic ledgers, circuit breakers, and pass@k / pass^k."""
from dataclasses import dataclass
import json
import math
import os
import pathlib
import tempfile

MAX_JSONL_BYTES = 1_048_576  # 1 MiB cap for streaming JSONL logs


@dataclass(frozen=True)
class BreakerThresholds:
    no_progress: int = 3
    same_error: int = 5
    output_decline_pct: float = 70.0
    perm_denials: int = 2


def write_ledger_atomic(path: pathlib.Path, payload: dict[str, object]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    fd, tmp_name = tempfile.mkstemp(prefix=".ledger-", suffix=".tmp", dir=path.parent)
    try:
        with os.fdopen(fd, "w", encoding="utf-8") as handle:
            json.dump(payload, handle, indent=2, sort_keys=True)
            handle.write("\n")
            handle.flush()
            os.fsync(handle.fileno())
        os.replace(tmp_name, path)
    except Exception:
        if os.path.exists(tmp_name):
            os.unlink(tmp_name)
        raise


def should_open_breaker(
    no_progress: int,
    same_error: int,
    output_decline_pct: float,
    perm_denials: int,
    limits: BreakerThresholds = BreakerThresholds(),
) -> str | None:
    if no_progress >= limits.no_progress:
        return "no_progress"
    if same_error >= limits.same_error:
        return "same_error"
    if output_decline_pct >= limits.output_decline_pct:
        return "output_decline"
    if perm_denials >= limits.perm_denials:
        return "permission_denial"
    return None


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
