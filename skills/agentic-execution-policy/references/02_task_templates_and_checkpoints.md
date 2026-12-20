# Task Structure, Freeze Gates & Quality Checkpoints

## Task Structure Standard

Every task step must declare measurable acceptance criteria and atomic
sub-tasks with zero undisclosed prerequisites:

```markdown
## Step N: {Title}

**Acceptance Criteria:**
- {Measurable, verifiable outcome 1}
- {Measurable, verifiable outcome 2}

### Sub-tasks
- [ ] {Atomic, single-unit sub-task 1}
- [ ] {Atomic, single-unit sub-task 2}
```

- Each sub-task must finish independently with a testable or observable result.
- Replace vague wording ("polish", "refactor nicely") with verifiable checks
  (command exit codes, exact file outputs, schema assertions).

## Mandatory Governance Gates

1. **Implementation Freeze**: Never create, modify, or delete production files
   until the task definition is validated and explicitly approved by the user.
2. **Step-by-Step Approval Gate**: After drafting any plan, design, or phase
   artifact, pause and present it for confirmation before moving to the next
   phase.
3. **Self-Contained Workflow Check**: Verify every step contains explicit
   acceptance criteria, follows workspace standards, includes self-review, and
   requests user review before declaring completion.
4. **Local Commit Gate**: After a phase passes Step 7 (`Review`) and Step 8
   (`Correct`), prompt the user to inspect the diff and commit the verified
   state before starting the next phase.

## Quality Checkpoint Matrix

| Checkpoint | Timing | Required Evidence |
| --- | --- | --- |
| Freeze Lift | Before Step 6 | Explicit approval matching the proposed scope |
| Phase Self-Review | Step 7 | Fresh verification output for every acceptance criterion |
| Standards Alignment | Step 8 | Encoding, link, formatting, and policy checks clean |
| Commit Gate | End of phase | Clean diff summary ready for user-approved commit |
