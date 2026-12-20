# Circuit Breakers, Stagnation Guards & Anti-Patterns

A loop without deterministic stagnation guards burns unbounded budget on
repeating errors or blocked permissions.

## Three-State Circuit Breaker

```text
CLOSED (normal running)
  |-- no_progress >= 3 OR same_error >= 5 OR output_decline >= 70% OR perm_denial >= 2
  v
OPEN (halted -- require human triage or explicit approved reset)
  |-- after explicit approved reset / single probe
  v
HALF_OPEN (1 cautious verification iteration)
  |-- real file/test progress -> CLOSED
  +-- stagnation/error repeats -> OPEN
```

## Default Thresholds

| Signal | Default Threshold | What It Catches |
| --- | ---: | --- |
| `CB_NO_PROGRESS_THRESHOLD` | `3` loops | Repeated turns producing zero Git diff or test progress |
| `CB_SAME_ERROR_THRESHOLD` | `5` loops | Identical compiler/test error fingerprint repeating endlessly |
| `CB_OUTPUT_DECLINE_THRESHOLD` | `70%` drop | Sudden collapse in substantive output |
| `CB_PERMISSION_DENIAL_THRESHOLD` | `2` denials | Agent repeatedly blocked by sandbox or allowlist policy |

## Minimal Python Circuit Breaker

```python
from dataclasses import dataclass


@dataclass(frozen=True)
class BreakerThresholds:
    no_progress: int = 3
    same_error: int = 5
    output_decline_pct: float = 70.0
    perm_denials: int = 2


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
```

## High-Severity Loop Anti-Patterns

| Anti-Pattern (`[-]`) | Failure Mode | Hardened Replacement (`[+]`) |
| --- | --- | --- |
| `CB_AUTO_RESET=true` in CI | Silently clears `OPEN` breaker; infinite runaway spend | Keep `CB_AUTO_RESET=false`; halt until human triage |
| Model-assigned `requires_approval` | Prompt injection flips flag to `false` -> destructive shell run | Host-enforced argv allowlists + OS sandbox |
| `YOLO Mode` on bare host | Irreversible deletes, credential theft, unreviewed push | Restrict strictly to ephemeral `--rm` containers + checkpoints |
| Killing host `docker exec` only | Inner orphaned command keeps mutating `/workspace` | Ephemeral `docker run --rm --name ...` + explicit `docker kill` |
| Credentials inside `/workspace` | Agent prints, leaks, or commits API keys | External `0600` env-file strictly outside bind mount |

## Remediation Diffs

```text
[-] BAD:  CB_AUTO_RESET=true
[+] GOOD: CB_AUTO_RESET=false   # Stay OPEN until explicit human triage
```

```text
[-] BAD:  if not tool_call.requires_approval: run_shell(tool_call.cmd)
[+] GOOD: if policy_engine.is_allowlisted(parse_argv(tool_call.cmd)) and sandbox.is_isolated:
              run_in_sandbox(tool_call.cmd)
          else:
              deny_or_escalate()
```

## Checklist

- [+] Circuit-breaker state persisted atomically (`tmp + mv`) with exact trip reason logged.
- [+] `CB_AUTO_RESET=false` verified across every unattended loop config.
- [+] Zero auto-approve / `YOLO Mode` outside disposable, network-restricted sandboxes.
- [+] Permissions enforced strictly outside the model via argv allowlists and OS sandboxes.
