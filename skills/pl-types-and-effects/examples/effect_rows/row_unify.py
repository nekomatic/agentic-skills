# Minimal original sketch: canonical sorted scoped-label effect rows,
# duplicate-safe tail unification with explicit closure flags, and
# conservative resume-kind lattice classification.
from __future__ import annotations

from dataclasses import dataclass
from enum import IntEnum


class ResumeKind(IntEnum):
    RESUME_NEVER = 0
    RESUME_TAIL = 1
    RESUME_SCOPED_ONCE = 2
    RESUME_SCOPED = 3
    RESUME_ONCE = 4
    RESUME_NORMAL = 5


@dataclass(frozen=True)
class EffectRow:
    labels: tuple[str, ...]
    tail: str | None  # None means closed row; str names open tail meta var.

    @property
    def is_closed(self) -> bool:
        return self.tail is None


def canonicalize(labels: list[str], tail: str | None) -> EffectRow:
    # Keep duplicates intentionally (scoped labels, Leijen 2005).
    return EffectRow(labels=tuple(sorted(labels)), tail=tail)


def multiset_diff(left: tuple[str, ...], right: tuple[str, ...]) -> tuple[list[str], list[str]]:
    r_pool = list(right)
    only_left: list[str] = []
    for lbl in left:
        if lbl in r_pool:
            r_pool.remove(lbl)
        else:
            only_left.append(lbl)
    return only_left, r_pool


def unify_rows(
    r1: EffectRow,
    r2: EffectRow,
    fresh_tail: str,
) -> tuple[EffectRow, dict[str, EffectRow]]:
    # Preserve both closure flags explicitly.
    closed1, closed2 = r1.is_closed, r2.is_closed
    ds1, ds2 = multiset_diff(r1.labels, r2.labels)
    subst: dict[str, EffectRow] = {}

    if not closed1 and not closed2:
        if r1.tail == r2.tail and (ds1 or ds2):
            raise ValueError("Infinite effect row unification")
        if ds2 and r1.tail is not None:
            subst[r1.tail] = canonicalize(ds2, fresh_tail)
        if ds1 and r2.tail is not None:
            subst[r2.tail] = canonicalize(ds1, fresh_tail)
        merged = canonicalize(list(r1.labels) + ds2, fresh_tail)
        return merged, subst

    if closed1 and closed2:
        if ds1 or ds2:
            raise ValueError(f"Closed effect row mismatch: {ds1} vs {ds2}")
        return r1, subst

    if closed1 and r2.tail is not None:
        if ds2:
            raise ValueError(f"Closed row missing labels: {ds2}")
        subst[r2.tail] = canonicalize(ds1, None)
        return r1, subst

    assert r1.tail is not None
    if ds1:
        raise ValueError(f"Closed row missing labels: {ds1}")
    subst[r1.tail] = canonicalize(ds2, None)
    return r2, subst


def classify_handler_clause(uses_resume: bool, tail_position: bool, escapes: bool) -> ResumeKind:
    if not uses_resume:
        return ResumeKind.RESUME_NEVER
    if escapes:
        return ResumeKind.RESUME_NORMAL
    if tail_position:
        return ResumeKind.RESUME_TAIL
    return ResumeKind.RESUME_ONCE
