# Self-Contained Plans, Three Iron Laws & Ledgered Execution

Prevent both under-planning on complex features and bureaucratic ceremony on
trivial edits.

## Proportional Sizing Fast-Path

- **Look before you ask:** inspect existing files first.
- **Trivial single-file edit:** state assumptions/defaults in one concise line
  and execute immediately (skip full design doc and SDD overhead).
- **Non-trivial feature or refactor:** compare 2--3 approaches -> approved
  design doc -> self-contained plan.

## Self-Contained Plan Contract

Write every task so an implementer with **zero prior session context** can
execute it deterministically:

- **`Owns:`** exact file paths created or modified (disjoint for parallel tasks).
- **`Consumes:`** exact input signatures, schemas, or files.
- **`Produces:`** exact output signatures, return types, or artifacts.
- **Global constraints:** verbatim style, security, and version boundaries.
- **`Review Focus:`** top **5** failure modes or edge inputs tests must pin.

```markdown
### Task 3: Enforce bounded upload size
- **Owns**: `src/upload/validator.py`, `tests/upload/test_validator.py`
- **Consumes**: `UploadHeader(content_length_bytes, content_type)`
- **Produces**: `Result(ValidatedUpload | RejectionReason)`
- **Review Focus**:
  1. Negative or zero length rejected.
  2. Exact cap boundary (`length == max`) accepted; `max + 1` rejected.
  3. Integer overflow on chunk sum avoided.
  4. Missing or spoofed content type rejected against allowlist.
  5. Error message omits internal filesystem paths.
```

## The Three Iron Laws

| Iron Law | Non-Negotiable Rule | Anti-Pattern Blocked |
| --- | --- | --- |
| 1. Test-First (TDD) | Write no production code until you watch a failing test fail **for the right reason** | Tests that always pass or miss the defect |
| 2. Systematic Debugging | Propose no fix before root-cause investigation and boundary evidence | Random patch-and-pray thrashing |
| 3. Fresh Verification | Claim no "done/pass" without running the verification command **fresh in this turn** and reading its output/exit code | "Should pass now" / stale summaries |

## Fresh Subagent-Per-Task vs. Inline Ledger

- **Subagent-per-task** (`>= 4` tasks or high-risk changes): dispatch a fresh
  implementer with zero inherited chat noise, run a two-part review (**spec
  compliance** + **code quality**), then run a whole-branch review.
- **Inline execution with ledger** (`1--3` short tasks): execute sequentially
  while updating a compact progress ledger.

## Ledgered Minor Rulings & Four Hard Escalation Gates

Keep momentum on tiny unambiguous plan gaps with a one-line ledger entry:

```markdown
- Ruling: Use UTC ISO-8601 timestamps in audit log -- matches existing repo logs -- low cost to adjust if locale format requested later.
```

**Stop immediately and ask the human** only for four hard gates:

1. Irreversible or destructive operations (drops, deletes, force-pushes).
2. Security-sensitive actions (auth, secrets, permissions, network exposure).
3. External side effects (push, merge, publish, sending messages).
4. Fundamentally broken or contradictory plan.

## Checklist

- [+] Every non-trivial task specifies `Owns`, `Consumes`, `Produces`, and top-5 `Review Focus`.
- [+] Fresh command output and exit codes cited for every pass claim.
- [+] Minor interpretations logged with `Ruling: {decision} -- {why} -- {cost if wrong}`.
- [-] Never trust a subagent's prose "all green" summary without checking the diff and verification output.
