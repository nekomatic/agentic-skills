# Initializer Harness & Default-`FAIL` `feature_list.json`

Prevent optimistic early-victory hallucinations across multi-window delivery
by separating one-time setup from single-feature coding loops.

## Two-Role Long-Running Harness Pattern

1. **Initializer (runs once):** creates a reproducible bootstrap script
   (`init.sh`), an append-only progress log, and a structured
   **`feature_list.json`** where **every** feature starts with
   **`"passes": false`**.
2. **Feature Coder (runs repeatedly in clean windows):** reads progress +
   `git log`, claims **one** failing item, implements it, runs the listed
   verification command, and flips `"passes": true` **only after observing
   passing output**.

## Minimal `feature_list.json` Schema

```json
[
  {
    "id": "F-01",
    "category": "security",
    "description": "Reject Windows ADS colons and reserved device names in paths.",
    "verify": "uv run pytest tests/test_paths.py -k test_ntfs",
    "passes": false
  },
  {
    "id": "F-02",
    "category": "limits",
    "description": "Clamp box formatter width to 100 and rows to 1000.",
    "verify": "uv run pytest tests/test_box.py -k test_bounds",
    "passes": false
  }
]
```

## Immutable Requirement Rule

Forbid coding sessions from deleting, weakening, or rewriting entries inside
`feature_list.json` -- only `"passes": false -> true` after real verification
evidence is permitted. Scope changes require an explicit new ID or coordinator
sign-off.

## Checklist

- [+] Every feature initialized to `"passes": false`.
- [+] Exactly one feature claimed per fresh window; repo left green before exit.
- [+] Commit SHA and exact verification output summary logged in progress note.
- [-] Never flip `"passes": true` from prose confidence without running the check.
