# Phase Checklists: Capped TCR (*Test && Commit || Revert*) Micro-Cycle Pipeline

## Contents

- [Phase 1: Discover](#phase-1-discover)
- [Phase 2: Plan](#phase-2-plan)
- [Phase 3: Implement (TCR Micro-Step)](#phase-3-implement-tcr-micro-step)
- [Phase 4: Verify](#phase-4-verify)
- [Phase 5: Hardening](#phase-5-hardening)
- [Phase 6: Sign-Off & Rollback Verification](#phase-6-sign-off--rollback-verification)

## Phase 1: Discover

- [ ] Target TFM confirmed within `.NET 8.0`, `.NET 9.0`, or `.NET 10.0` (zero post-.NET 10 targets).
- [ ] `git status --short` verified **completely clean** (zero uncommitted user modifications, staged changes, or conflicting untracked files).
- [ ] Active git branch verified NOT to be `main`, `master`, or a protected release branch.
- [ ] Task confirmed suitable for small independent micro-steps (`<= 3` files, no DB migrations, no expected multi-file red states).
- [ ] Fast, deterministic `dotnet test --filter...` command confirmed running quickly with zero `Task.Delay`, live network, or flaky tests.
- [ ] Note: Never run `dotnet test` inside untrusted third-party reference checkouts or uninspected directories.

## Phase 2: Plan

- [ ] **GATE-1** explicitly approved by human: clean tree confirmed, exact file allowlist for scoped revert defined, and mode selected (**Relaxed TCR** default vs. **Strict TCR**).
- [ ] Work decomposed into tiny micro-steps (5--20 lines, one observable invariant per step, max **5** steps per session).
- [ ] Rollback anchor commit SHA (`base_sha`) recorded before Step 1.

## Phase 3: Implement (TCR Micro-Step)

- [ ] Edited ONLY the pre-declared file(s) for the current single micro-step.
- [ ] Executed targeted test command immediately after edit (no batching multiple changes).
- [ ] On **PASS**: staged ONLY the current step files and committed with concise descriptive message (`tcr: <step>`).
- [ ] On **FAIL**: reverted ONLY the scoped step files (`git restore -- <prod-files>` in Relaxed mode; `git restore -- <step-files>` in Strict mode).
- [ ] NEVER executed `git reset --hard`, `git clean -fd`, or `git checkout.`.
- [ ] Revert counter incremented on failure; stopped immediately at **2** consecutive reverts (**GATE-2**).
- [ ] Session cap respected (paused after **5** committed steps or **10** total cycles).

## Phase 4: Verify

- [ ] Full affected test project passes cleanly on target `.NET 8/9/10` (not just the narrow filter).
- [ ] `ArchUnitNET` and Roslyn CI gates (`BannedApiAnalyzers`, `VSTHRD*`, `MA*`) pass if present.
- [ ] `git status` is clean and `git log base_sha..HEAD` contains only green, coherent micro-step commits.

## Phase 5: Hardening

- [ ] **C# hygiene gate**: Zero `null!` / `!.` suppressions introduced (use `Option<T>`, `Result<T, E>`, `Try*`, `required init`, or `[]`); new internal types are `internal sealed` (`public` only for exported APIs); DTOs/values are immutable (`sealed record`, `readonly record struct`, `init`); buffer helpers use `Span<T>`/`ReadOnlySpan<T>`.
- [ ] Diff reviewed for accidental skipped tests (`[Fact(Skip=...)]`), weakened assertions, or dead helper code introduced to force green commits.
- [ ] Any temporary debug output removed via a green micro-step commit.
- [ ] **GATE-3** approved before squashing, rebasing, or pushing commits to any remote.

## Phase 6: Sign-Off & Rollback Verification

- [ ] Base anchor SHA (`base_sha`) and final commit SHA documented for instant branch rollback.
- [ ] Summary reports committed steps, reverted attempts (with root cause), and final suite verification status.
- [ ] Recommended next action stated (continue next batch, switch to full TDD/domain pipeline, or hand off to `testing & observability read only review checks`).
