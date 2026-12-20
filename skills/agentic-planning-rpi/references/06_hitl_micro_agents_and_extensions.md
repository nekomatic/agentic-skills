# Tool-Pause HITL Control Flow & Fail-Closed Extension Hooks

Deterministic host code -- not an unconstrained LLM loop -- owns control flow,
human approval pauses, retry budgets, and mandatory policy hook enforcement.

## Pause-Between-Select-and-Invoke Loop

```text
Deterministic App Loop
  1. Build compact state context
  2. Ask LLM for next structured intent (JSON schema)
  3. Inspect intent BEFORE executing:
       - request_human_input? -> Persist state, notify user, exit cleanly
       - high_impact_tool?    -> PAUSE BEFORE INVOKING, await approval token
       - safe_read_tool?      -> Execute immediately, append compact result
  4. On consecutive error count >= 3 -> Compact error summary, reset or escalate
```

- Scope each focused micro-agent to roughly **`3--20` steps** rather than a
  monolithic unbounded session.
- Feed **concise formatted errors** (never 500-line stack dumps) back into
  context and cap self-healing retries at **`<= 3` consecutive attempts**.
- Model human input/approval requests as explicit structured intents carrying
  `urgency` and concrete `choices`, never as `while True: sleep(...)` polling.

## Hardening Fail-Open `.specify/extensions.yml` Hooks

A common hazard in declarative extension registries is warning and **continuing
normally** when YAML fails to parse -- silently skipping even `optional: false`
mandatory policy hooks. Separate optional convenience hooks from mandatory
gates and fail closed on parse errors:

```yaml
hooks:
  - id: format-check
    optional: true
    on_parse_error: warn_and_continue
  - id: secret-and-license-gate
    optional: false
    on_parse_error: fail_closed_abort
    command: uv run python scripts/check_policy.py
```

```python
def resolve_hook_policy(parse_failed: bool, has_mandatory_hooks: bool) -> str:
    if parse_failed and has_mandatory_hooks:
        return "ABORT"  # Fail closed until fixed or explicitly overridden.
    return "WARN" if parse_failed else "PROCEED"
```

## Checklist

- [+] Structured human approval intents with `urgency` and `choices`.
- [+] Pause strictly between tool selection and tool execution.
- [+] Micro-agent step count bounded (`3--20` steps); error retries `<= 3`.
- [+] Mandatory policy hooks (`optional: false`) fail closed on YAML/schema errors.
