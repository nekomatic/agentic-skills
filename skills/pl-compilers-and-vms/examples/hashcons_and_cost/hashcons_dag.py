# Minimal original sketch: weak-reference hash-consed DAG interner with typed
# bit-exact literal keys so bool/int/float, -0.0/+0.0, and NaNs never collide.
from __future__ import annotations

import math
import struct
import weakref
from dataclasses import dataclass


def literal_key(arg: object) -> tuple[object, ...]:
    if isinstance(arg, bool):
        return ("bool", arg)
    if isinstance(arg, int):
        return ("int", arg)
    if isinstance(arg, float):
        bits = struct.unpack("<Q", struct.pack("<d", arg))[0]
        return ("f64_bits", bits, math.isnan(arg))
    return (type(arg).__qualname__, arg)


@dataclass(frozen=True, eq=False)
class DagNode:
    op: str
    dtype: str
    srcs: tuple[int, ...]
    arg: object = None


class HashConsTable:
    def __init__(self) -> None:
        self._memo: weakref.WeakValueDictionary[tuple[object, ...], DagNode] = (
            weakref.WeakValueDictionary()
        )

    def intern(self, op: str, dtype: str, srcs: tuple[int, ...], arg: object = None) -> DagNode:
        key = (op, dtype, srcs, literal_key(arg))
        existing = self._memo.get(key)
        if existing is not None:
            return existing
        node = DagNode(op=op, dtype=dtype, srcs=srcs, arg=arg)
        self._memo[key] = node
        return node
