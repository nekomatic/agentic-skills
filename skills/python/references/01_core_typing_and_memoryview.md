# 01. Strict Typing, Frozen Slotted Dataclasses & Zero-Copy `memoryview`

## Contents

- [1. Static Typing Contracts & `py.typed`](#1-static-typing-contracts--pytyped)
- [2. PEP 695 Generics & `RUF053`](#2-pep-695-generics--ruf053)
- [3. Immutable Slotted Value Objects](#3-immutable-slotted-value-objects)
- [4. Module Visibility & Explicit Public Surfaces](#4-module-visibility--explicit-public-surfaces)
- [5. Zero-Copy `memoryview` & Buffer Protocol](#5-zero-copy-memoryview--buffer-protocol)
- [6. Checklist](#6-checklist)

## 1. Static Typing Contracts & `py.typed`

- Ship a `py.typed` marker file (PEP 561) inside distributed library packages
  and gate CI with strict `mypy` or `pyright`.
- Prefer structural **`Protocol`** (PEP 544) over deep abstract base class
  hierarchies when callers only need a behavior contract.
- Use **`ParamSpec`** (PEP 612) to preserve callable parameter and return
  signatures across decorators and wrappers.
- Use **`Annotated`** (PEP 593) for validation or unit metadata, **`Literal`**
  for closed discriminator tags, and **`Final`** for module constants and
  non-reassigned attributes.
- Narrow `None` and union branches explicitly; do not leak unchecked `Any`
  across module or API boundaries.

## 2. PEP 695 Generics & `RUF053`

On Python `3.12+`, use PEP 695 inline type parameter syntax consistently:

```python
type KeyValue[K, V] = tuple[K, V]


class ResultBox[T]:
    def __init__(self, value: T) -> None:
        self._value = value

    def unwrap(self) -> T:
        return self._value
```

Enable Ruff **`RUF053`**: never mix PEP 695 class/function type parameters
(`class Foo[T]`) with legacy `Generic[T]` inheritance in the same definition.
Pick pure PEP 695 on Python `3.12+` codebases.

## 3. Immutable Slotted Value Objects

Default internal domain records and pre-validated value carriers to
**`@dataclass(frozen=True, slots=True)`**:

- `frozen=True` prevents accidental field reassignment after construction.
- `slots=True` removes per-instance `__dict__` overhead, reduces RAM footprint
  on high-count objects, speeds attribute access, and rejects typo attributes.
- Use immutable `tuple` and `frozenset` for nested collections because
  `frozen=True` alone is shallow.

```python
from dataclasses import dataclass
from typing import Final

MAX_FRAME_BYTES: Final[int] = 65_536


@dataclass(frozen=True, slots=True)
class FrameHeader:
    magic: int
    length: int
    flags: tuple[str, ...] = ()
```

Use `field(default_factory=...)` whenever a mutable default container is
genuinely required on a non-frozen internal accumulator; never write `= []` or
`= {}`.

## 4. Module Visibility & Explicit Public Surfaces

- Prefix internal helpers, state fields, and module-private utilities with a
  leading underscore (`_parse_header`, `_validate_range`).
- Declare an explicit `__all__` tuple or list in public library modules so
  re-exports and wildcard inspection remain intentional.

## 5. Zero-Copy `memoryview` & Buffer Protocol

Slicing plain `bytes` (`buf[1024:2048]`) allocates and copies a new buffer on
every slice. For binary protocols, socket frames, audio/sensor chunks, or
shared-memory segments, wrap backing storage in **`memoryview(buf)`** inside a
`with` block so slices share memory without copying.

```python
from dataclasses import dataclass
from typing import Final, Protocol

MAX_FRAME_BYTES: Final[int] = 65_536


class FrameSink(Protocol):
    def write_slice(self, view: memoryview) -> None: ...


@dataclass(frozen=True, slots=True)
class FrameHeader:
    magic: int
    length: int


def forward_payload(buf: bytes, header: FrameHeader, sink: FrameSink) -> None:
    if header.length < 0 or header.length > MAX_FRAME_BYTES:
        raise ValueError("Frame length out of bounds.")
    with memoryview(buf) as mv:
        sink.write_slice(mv[4 : 4 + header.length])
```

`memoryview` composes directly with `struct.unpack_from`, buffer-protocol I/O
writes, and array libraries (such as `numpy.frombuffer`) without intermediate
copies. Release the view via the `with` statement when mutating a backing
`bytearray` afterward so `BufferError` is avoided.

## 6. Checklist

- `[+]` `py.typed` marker included for typed libraries; strict `mypy`/`pyright` clean.
- `[+]` `Protocol`, `ParamSpec`, `Annotated`, `Literal`, and `Final` used cleanly.
- `[+]` Pure PEP 695 generic syntax (`RUF053` clean; no mixed `Generic[T]`).
- `[+]` Internal DTOs use `@dataclass(frozen=True, slots=True)` with immutable nested types.
- `[+]` `_`-prefixed private helpers and explicit `__all__` on public modules.
- `[+]` Large binary slicing uses `with memoryview(buf) as mv:`.
