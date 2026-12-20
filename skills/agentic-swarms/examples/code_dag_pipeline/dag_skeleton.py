"""Minimal conceptual code-driven DAG with schema validation and model tiering."""
from dataclasses import dataclass
import random


@dataclass(frozen=True)
class SliceFinding:
    target: str
    severity: str
    summary: str


@dataclass(frozen=True)
class VerificationVerdict:
    approved: bool
    blockers: tuple[str, ...]


def host_dedupe(findings: list[SliceFinding]) -> list[SliceFinding]:
    """Zero-token deterministic host aggregation before synthesis."""
    seen: set[tuple[str, str]] = set()
    ordered: list[SliceFinding] = []
    for item in sorted(findings, key=lambda f: (f.target, f.severity)):
        key = (item.target, item.summary)
        if key not in seen:
            seen.add(key)
            ordered.append(item)
    return ordered


def backoff_delay(
    attempt: int,
    base: float = 0.5,
    cap: float = 10.0,
    retry_after: float | None = None,
) -> float:
    """Bounded jittered retry backoff honoring clamped retry_after."""
    if retry_after is not None:
        return min(max(0.0, retry_after), cap)
    exp = min(base * (2 ** attempt), cap)
    return random.uniform(exp * 0.5, exp)
