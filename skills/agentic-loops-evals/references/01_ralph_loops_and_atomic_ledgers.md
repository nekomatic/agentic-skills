# Ralph Fresh-Context Loops & Atomic Ledgers

Long in-context retry loops suffer progressive **context rot**: failed diffs,
giant logs, and dead-end hypotheses crowd out the original specification. A
**Ralph loop** executes one bounded micro-task per fresh process, writes
durable state to disk and Git, and exits cleanly before starting the next item.

## Loop Architecture

```text
[Task Ledger on Disk] -> [Fresh Agent Process (1 task)] -> [Deterministic Verify]
         ^                                                           |
         +---- [Atomic tmp+mv update + Git commit / CB check] <------+
```

```text
while not done and breaker != OPEN and iteration <= MAX_ITERS:
    1. Read immutable prompt + progress ledger + failing test output
    2. Invoke coding agent (fresh context, bounded timeout & budget)
    3. Cap (1 MiB) & parse JSONL response; inspect git diff & protected files
    4. Run deterministic tests / linters (host-controlled)
    5. Update circuit breaker & write ledger atomically (tmp + mv)
```

## Atomic Progress Ledger Updates (`tmp + mv`)

Never rewrite a JSON or Markdown state ledger directly in place: a crash or
timeout mid-write corrupts the entire loop history. Write to a sibling temp
file, flush and `fsync`, then atomically replace:

```python
import json
import os
import pathlib
import tempfile


def write_ledger_atomic(path: pathlib.Path, payload: dict[str, object]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    fd, tmp_name = tempfile.mkstemp(prefix=".ledger-", suffix=".tmp", dir=path.parent)
    try:
        with os.fdopen(fd, "w", encoding="utf-8") as handle:
            json.dump(payload, handle, indent=2, sort_keys=True)
            handle.write("\n")
            handle.flush()
            os.fsync(handle.fileno())
        os.replace(tmp_name, path)
    except Exception:
        if os.path.exists(tmp_name):
            os.unlink(tmp_name)
        raise
```

## `1 MiB` JSONL Parse Guard

Truncated or runaway streaming CLI dumps can hang or OOM `jq` or JSON parsers
inside the loop controller. Check byte size before parsing and fall back to
bounded tail text extraction when a stream exceeds **`1,048,576` bytes (1 MiB)**.

## Pre-Loop Critical File Integrity Check

Before and after every iteration, verify hashes of protected control files
(loop scripts, test harnesses, lockfiles, policy files, CI workflows). Abort
immediately if an autonomous iteration modifies protected files outside its
assigned scope.

## Checklist

- [+] Disk and Git commit history serve as durable memory; chat history is disposable.
- [+] State files updated strictly via `tmp + os.replace` on the same volume.
- [+] JSONL stream parsing capped at `1,048,576` bytes (1 MiB).
- [+] Critical harness, test, and CI files hash-verified each iteration.
