# 02. Secret Masking & IEEE-754 / `Decimal` Numeric Hygiene

## Contents

- [1. `SecretStr`, `SecretBytes` & Constant-Time Comparison](#1-secretstr-secretbytes--constant-time-comparison)
- [2. Rejecting `NaN` & `Infinity` at Ingress](#2-rejecting-nan--infinity-at-ingress)
- [3. `Decimal` Construction (`RUF032`) & Float Equality (`RUF069`)](#3-decimal-construction-ruf032--float-equality-ruf069)
- [4. Python Numeric & Boolean Key Collisions](#4-python-numeric--boolean-key-collisions)
- [5. Checklist](#5-checklist)

## 1. `SecretStr`, `SecretBytes` & Constant-Time Comparison

- Wrap API keys, passwords, signing keys, and bearer tokens in Pydantic
  **`SecretStr`** or **`SecretBytes`**. Their `repr`, `str`, and default JSON
  serialization mask values automatically (`'**********'`), reducing accidental
  exposure in logs, telemetry, and tracebacks.
- Pair secret fields with **`hide_input_in_errors=True`** on `ConfigDict` so
  malformed-payload `ValidationError` messages never echo raw credentials or
  PII.
- Compare secrets, HMAC tags, and tokens in constant time using
  **`secrets.compare_digest(a, b)`** rather than `==`. Only call
  `.get_secret_value()` at the exact boundary that signs or transmits the
  credential.

## 2. Rejecting `NaN` & `Infinity` at Ingress

By default, Pydantic allows non-finite IEEE-754 floats (`NaN`, `Infinity`,
`-Infinity`). Non-finite values break JSON compliance across strict parsers,
poison downstream aggregations, and bypass naive range comparisons
(`NaN < 0` is `False`).

Define a reusable alias and apply it to every external float field:

```python
from typing import Annotated
from pydantic import AllowInfNan

FiniteFloat = Annotated[float, AllowInfNan(False)]
```

Never set `AllowInfNan(True)` on public API, configuration, or financial DTOs
unless non-finite IEEE-754 values are explicitly specified and handled.

## 3. `Decimal` Construction (`RUF032`) & Float Equality (`RUF069`)

- **`RUF032` (`decimal-from-float-literal`)**: Passing a binary `float` to
  `Decimal(...)` embeds IEEE-754 rounding noise directly into the decimal
  representation (e.g., `Decimal(0.1)` stores
  `0.1000000000000000055511151231257827021181583404541015625`). Always pass a
  string literal (`Decimal("0.10")`) or convert with `Decimal(str(x))`.
- **`RUF069`**: Never compare floating-point values with exact `==`. Use
  `math.isclose(a, b, rel_tol=1e-9, abs_tol=1e-12)` with explicit tolerances
  matched to the domain scale.

```python
from decimal import Decimal
import math

UNIT_PRICE = Decimal("19.95")


def totals_match(observed: float, expected: float) -> bool:
    return math.isclose(observed, expected, rel_tol=1e-9, abs_tol=1e-12)
```

For currency, billing, ledger quantities, and exact tax rules, compute strictly
with `Decimal` end-to-end and serialize amounts as strings on JSON boundaries
when precision must survive client languages.

## 4. Python Numeric & Boolean Key Collisions

In Python `dict` and `set` lookups (including caches, memo tables, and IR
deduplication keys):

- `True == 1` and `hash(True) == hash(1)`
- `1 == 1.0` and `hash(1) == hash(1.0)`
- `-0.0 == +0.0` and `hash(-0.0) == hash(+0.0)`

Whenever exact type identity or signed-zero distinction matters, tag cache or
deduplication keys explicitly (for example `(type(val), struct.pack("!d", val))`
for IEEE-754 floats, or `(type(val), val)` for mixed scalar types).

## 5. Checklist

- `[+]` Credentials wrapped in `SecretStr`/`SecretBytes` and compared via `secrets.compare_digest`.
- `[+]` External DTOs use `hide_input_in_errors=True` and `FiniteFloat` (`AllowInfNan(False)`).
- `[+]` All `Decimal` values constructed from strings (`RUF032` clean).
- `[+]` All float comparisons use `math.isclose` (`RUF069` clean).
- `[+]` Cache/memo keys tag types when `bool`/`int`/`float` or `-0.0`/`+0.0` cannot collide.
