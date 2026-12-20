# Runtime SDK Guardrails, Tripwires & Bounded Retry Backoff

Separate hard safety halts from recoverable policy hints, and bound every
external retry loop deterministically.

## Hard Input / Output `tripwire_triggered`

Input and output guardrails return a structured verdict carrying
`tripwire_triggered: bool`. When `True`, the runner **short-circuits execution
immediately** before forwarding unsafe input downstream or releasing disallowed
output:

```python
from dataclasses import dataclass


@dataclass(frozen=True)
class GuardrailVerdict:
    tripwire_triggered: bool
    reason: str
```

## Three-State Tool Guardrail Outcomes

| Outcome | Behavior | Example Use |
| --- | --- | --- |
| `allow` | Execute tool normally | Valid workspace path and schema |
| `reject_content` | Skip tool; return corrective message to model | Recoverable policy mistake (bad optional flag) |
| `raise_exception` | Hard-abort agent run immediately | Prompt injection, secret exfiltration, destructive path |

Use `reject_content` when the model can safely self-correct; reserve
`raise_exception` and `tripwire_triggered = True` for hard security
boundaries.

## Normalized Bounded Retry Backoff

Combine exponential backoff with jitter, honor clamped `retry_after` hints, cap
both attempt count and total elapsed deadline, and **short-circuit immediately**
on `is_abort` or non-retryable `4xx` validation/auth errors:

```python
import random


def backoff_delay(
    attempt: int,
    base: float = 0.5,
    cap: float = 10.0,
    retry_after: float | None = None,
) -> float:
    if retry_after is not None:
        return min(max(0.0, retry_after), cap)
    exp = min(base * (2 ** attempt), cap)
    return random.uniform(exp * 0.5, exp)
```

Retrying auth failures, schema mismatches, or explicit aborts wastes budget and
triggers upstream rate limits.

## Checklist

- [+] Hard input/output boundaries emit `tripwire_triggered`.
- [+] Tool guardrails distinguish `allow`, `reject_content`, and `raise_exception`.
- [+] Retries combine jitter, clamped `retry_after`, attempt/deadline caps, and `is_abort` bypass.
- [-] Never run infinite retry loops without `max_delay` and jitter.
