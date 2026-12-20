# Tunnel Vision Trigger

Concrete, enforceable rule for detecting when an agent is stuck.

## The 3-Retry Rule

> If an agent has attempted **3 variations** of the same fundamental approach
> without progress, the Step-Back Protocol **MUST** fire before any further work.

## Definitions

### "Same Fundamental Approach"

Variations of the same strategy, not structurally different solutions.

| Same Approach (counts toward 3) | Different Approach (resets counter) |
| --- | --- |
| Try parsing with regex A, then regex B, then regex C | Switch from regex parsing to grammar-based parsing |
| Adjust parameters of the same algorithm | Switch to a different algorithm |
| Fix the same function 3 times | Redesign the module interface |
| Test same hypothesis with different data subsets | Formulate a new hypothesis |

### "Without Progress"

No meaningful change in the problem's state.

| Counts as Progress (resets counter) | Does NOT Count as Progress |
| --- | --- |
| New evidence that narrows the hypothesis space | Same error in a different form |
| Partial success (some tests pass, some fail) | Complete failure with a different error message |
| Identification of a root cause | Speculation about possible causes |
| Reduced scope of the problem | Same scope, different attempt |

## Trigger Locations

| Context | How Agent Detects 3 Retries | Action |
| --- | --- | --- |
| Research investigation | `3+` refuted experiments against the same hypothesis | Fire Step-Back Protocol |
| Code implementation | `3` consecutive failed compile/test cycles on the same approach | Fire Step-Back Protocol |
| Any workflow | Agent self-assessment: "I am trying the same thing again" | Fire Step-Back Protocol |

## After Trigger Fires

1. **HALT** all current work immediately.
2. Execute the full [Step-Back Protocol](step-back-protocol.md) (all 5 steps).
3. Resume work only after Step 5 (Record CoH Entry) is complete.
4. Resume with the new approach from Step 4 (Lateral Pivot).
