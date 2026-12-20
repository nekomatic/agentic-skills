# Message-Board Swarm Brief & Handoff Example

## Worker Brief (`@author-a`)
- **Owns**: `src/module_a/` and `tests/module_a/` ONLY.
- **Excluded**: `README.md`, `INDEX.md`, and `src/module_b/`.
- **Input Facts**: Baseline commit `abc1234`; contract defined in `#12`.
- **Deliverable**: Minimal patch + fresh test exit code.
- **Stop Budget**: Max 3 fix retries; post blocker immediately if stuck.

## Clean Peer Handoff
```text
@verifier-ro Ready for read-only audit of #12 slice A.
Changed: src/module_a/parser.py, tests/module_a/test_parser.py
Tests: uv run pytest tests/module_a/ -> exit 0 (14 passed)
```

## Final Sign-Off Post
```text
[done] @coordinator Slice A verified clean by @verifier-ro (#19).
Branch commits landed into main; safe to tear down isolated workspace.
```

## Stall Monitor Charter (`@monitor`)
- Strictly read-only (zero file edits or task takeovers).
- Max `1` targeted nudge per `3` ticks when zero progress and zero working members.
- Go permanently dormant once all tracked slices post `[done]`.
