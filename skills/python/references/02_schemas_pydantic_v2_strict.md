# 02. Pydantic v2 Strict `ConfigDict` & Rust-Core Performance

## Contents

- [1. Lock External DTO Boundaries](#1-lock-external-dto-boundaries)
- [2. Shallow `frozen=True` & Nested Immutability](#2-shallow-frozen-true--nested-immutability)
- [3. `model_validate_json`, Module-Level `TypeAdapter` & `TaggedUnion`](#3-model_validate_json-module-level-typeadapter--taggedunion)
- [4. Concrete Container Types & `pydantic-core` Fast Paths](#4-concrete-container-types--pydantic-core-fast-paths)
- [5. `model_construct` Bypass Restrictions](#5-model_construct-bypass-restrictions)
- [6. Checklist](#6-checklist)

## 1. Lock External DTO Boundaries

Default Pydantic v2 configuration is permissive: `extra="ignore"`,
`frozen=False`, `strict=False`, and `hide_input_in_errors=False`. On any model
receiving HTTP, queue, CLI, file, or external API data, lock down all four
settings on a shared base class:

```python
from typing import Annotated, Literal
from pydantic import AllowInfNan, BaseModel, ConfigDict, Field, SecretStr, TypeAdapter

FiniteFloat = Annotated[float, AllowInfNan(False)]


class StrictDto(BaseModel):
    model_config = ConfigDict(
        frozen=True,
        extra="forbid",
        strict=True,
        hide_input_in_errors=True,
    )


class TokenEvent(StrictDto):
    kind: Literal["token"]
    api_key: SecretStr
    score: FiniteFloat


class PingEvent(StrictDto):
    kind: Literal["ping"]
    seq: int = Field(ge=0)


EventUnion = Annotated[TokenEvent | PingEvent, Field(discriminator="kind")]
EVENT_ADAPTER: TypeAdapter[EventUnion] = TypeAdapter(EventUnion)


def parse_event(raw_utf8: bytes) -> EventUnion:
    return EVENT_ADAPTER.validate_json(raw_utf8)
```

Why each flag matters:

| Flag | Default | Hardened | Protection |
| --- | --- | --- | --- |
| `frozen` | `False` | `True` | Blocks post-validation field mutation aliasing |
| `extra` | `"ignore"` | `"forbid"` | Fails closed on typos and unexpected injected keys |
| `strict` | `False` | `True` | Prevents implicit coercion (`"123"` -> `123`, `1` -> `True`) |
| `hide_input_in_errors` | `False` | `True` | Stops `ValidationError` tracebacks from echoing PII/secrets |

## 2. Shallow `frozen=True` & Nested Immutability

`frozen=True` blocks reassigning top-level fields (`dto.items = ...`), **not**
mutating inner containers (`dto.items.append(...)`). Whenever a frozen model
must remain truly immutable and hashable, type nested collections as `tuple`
and `frozenset` rather than `list`, `dict`, or `set`.

## 3. `model_validate_json`, Module-Level `TypeAdapter` & `TaggedUnion`

- Call **`Model.model_validate_json(raw_utf8)`** directly on `bytes` or `str`
  payloads rather than `Model.model_validate(json.loads(raw))`. Direct JSON
  validation executes inside Rust `pydantic-core` without allocating
  intermediate Python dicts.
- Hoist **`TypeAdapter[T]`** to module scope so its compiled Rust schema
  validator is constructed once and reused across every request. Rebuilding
  `TypeAdapter(T)` inside loops or request handlers destroys performance.
- Tag discriminated unions with **`Literal`** fields plus
  **`Field(discriminator="kind")`** (or `Discriminator` + `Tag`) for `O(1)`
  variant dispatch instead of slow sequential trial matching across plain
  unions.

## 4. Concrete Container Types & `pydantic-core` Fast Paths

Prefer concrete `list`, `tuple`, and `dict` annotations over abstract
`Sequence` or `Mapping` on hot DTO boundaries so `pydantic-core` takes fast
typed paths. Never subclass Python builtins directly as schema field types.

## 5. `model_construct` Bypass Restrictions

`Model.model_construct(...)` silently skips `extra="forbid"`, type checks, and
every validator.

- **Permitted only**: reconstructing already-validated internal cache entries
  or trusted database rows when profiling proves validation dominates CPU, with
  a clear inline comment documenting the trusted origin.
- **Forbidden**: passing HTTP bodies, queue messages, CLI flags, uploaded
  files, or LLM outputs into `model_construct`.

## 6. Checklist

- `[+]` External DTOs inherit `ConfigDict(frozen=True, extra="forbid", strict=True, hide_input_in_errors=True)`.
- `[+]` Nested collections in frozen DTOs use `tuple` / `frozenset`.
- `[+]` Raw JSON goes through `model_validate_json` or module-level `TypeAdapter[T]`.
- `[+]` Discriminated unions use `Literal` + `Field(discriminator=...)`.
- `[+]` Zero untrusted inputs reach `model_construct`.
