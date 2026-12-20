# Anti-Tunnel-Vision Patterns & Lateral Pivot Design

Recognizing recurring cognitive traps early prevents burning entire iteration
budgets on minor tweaks to a fundamentally flawed model.

## Common Tunnel-Vision Traps

| Trap | Warning Sign | Structural Pivot |
| --- | --- | --- |
| Local-optimum patching | Adding special-case `if` branches after every failing edge test | Re-examine input grammar/invariants; switch data model or parser |
| Wrong-layer optimization | Tuning micro-code while ignoring I/O, lock contention, or wrong algorithm | Profile layer boundaries first; measure before changing code |
| Stale mental model | Editing code based on memory of an API/flag instead of reading disk | Re-read authoritative source, schema, or installed version docs |
| Symptom masking | Catching broader exceptions, adding sleeps, or loosening tolerances | Reproduce deterministically and trace backward to origin |
| Oscillating fixes | Patch A breaks test B; patch B breaks test A | Identify the shared invariant both paths must satisfy simultaneously |

## Lateral Pivot Checklist

When designing Step 4 (`LATERAL PIVOT`), verify the new candidate:

1. **Changes the mechanism**, not merely parameters, regex syntax, or timeouts.
2. **Eliminates the violated assumption** identified in Step 3 (`RECONCILE`).
3. **Preserves all hard project constraints** (security, API compatibility,
   test integrity).
4. **Has a fast falsification check** (single minimal test or measurement that
   proves the pivot works or fails before full implementation).

## When to Escalate Instead of Pivoting

Stop and hand the CoH record to the user when:

- The only viable pivot violates an approved architecture contract, security
  boundary, or public API.
- The failure depends on missing external credentials, unavailable hardware, or
  ambiguous product requirements.
- Two distinct lateral pivots have also failed after fresh first-principles
  re-evaluation.
