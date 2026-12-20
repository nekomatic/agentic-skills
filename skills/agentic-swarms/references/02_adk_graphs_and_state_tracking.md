# ADK Graph Workflows, Branch Isolation & State-Write Tracking

## Migrating Linear Helpers to Graph `Workflow`

Linear orchestration wrappers (`SequentialAgent`, `ParallelAgent`, `LoopAgent`)
are trending toward unified **graph-based `Workflow`** engines so branching,
retry edges, join semantics, and observability share one declarative graph
model. Check your installed ADK version documentation before pinning new
services to legacy wrapper classes.

## Sub-Branch Isolation for Concurrent Children

When running child agents concurrently under one parent session, fork each
child's execution path cleanly (`_BranchPath.create_sub_branch`) so parallel
event streams and tool traces never collide across siblings:

```text
parent_branch = "orchestrator"
child_a_branch = create_sub_branch(parent_branch, "analyst-a")
child_b_branch = create_sub_branch(parent_branch, "analyst-b")
# Run concurrently; join only final validated artifacts onto parent_branch.
```

## Scoped Escalation & The `LoopAgent` Callback Trap

- **Scoped escalation unwinding**: In nested parallel workflows, escalations
  unwind only to the enclosing loop or workflow boundary instead of aborting
  unrelated sibling branches.
- **`[-]` Trap: `before_agent_callback` setting `escalate = True` without
  returning content**: In `LoopAgent`, setting `escalate = True` inside
  `before_agent_callback` without returning replacement `Content` **still
  executes the sub-agent once** before exiting the loop!

```text
[-] Bad:  before_agent_callback sets escalate=True, returns None -> sub-agent STILL runs once
[+] Good: graph edge checks condition BEFORE entering node       -> 0 wasted executions
[+] Good: callback returns explicit terminal Content + escalate  -> immediate short-circuit
```

## `ContextVar` State-Write Ownership Tracking

Use a task-local `ContextVar` tracker to record exact `state_delta` keys
written by each concurrent branch and catch silent races:

```python
from contextlib import contextmanager
from contextvars import ContextVar

_written_keys: ContextVar[set[str] | None] = ContextVar("_written_keys", default=None)


@contextmanager
def track_state_writes():
    keys: set[str] = set()
    token = _written_keys.set(keys)
    try:
        yield keys
    finally:
        _written_keys.reset(token)
```

Check `branch_a_keys & branch_b_keys`: any non-empty intersection reveals a
concurrent state-overwrite bug immediately. Always reset the `ContextVar` token
inside `finally` so async worker pools never leak tracking state.

## Checklist

- [+] Unified graph `Workflow` edges preferred over nested legacy loop wrappers.
- [+] Concurrent children run on isolated sub-branches and join validated outputs only.
- [+] Early-exit callbacks either use pre-node edges or return terminal content.
- [+] `ContextVar` state-write sets audited for disjointness and reset in `finally`.
