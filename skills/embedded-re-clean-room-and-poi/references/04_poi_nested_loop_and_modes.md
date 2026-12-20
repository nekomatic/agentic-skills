# 04. POI-Guided Nested Loop Protocol & Investigation Modes

## Contents

- [1. Three Investigation Modes (A / B / C)](#1-three-investigation-modes-a--b--c)
- [2. Nested Loop Pseudocode (Loop 0 -> Loop 3)](#2-nested-loop-pseudocode-loop-0---loop-3)
- [3. Divergence Classes & Triage Tree](#3-divergence-classes--triage-tree)
- [4. Verdicts, Budgets & Non-Negotiable Rules](#4-verdicts-budgets--non-negotiable-rules)

## 1. Three Investigation Modes (A / B / C)

- **Mode A (Baseline Assembly Parity via `firmware-mod/`)**: Authentic factory
  EPROMs (`0x7F19` / `0x4674`) in `16.0 MHz` lockstep via `WithDefaultFirmwares`
  and `firmware-mod/` POI catalogs. Never rely on `firmware-clean/` (0 POIs).
- **Mode B (Feature-Flagged Mod Verification)**: Custom builds (`M3.11.xx` /
  `M1.52.xx`) via `WithModFirmwares` + `LoadModPoiCatalogs` (requires Step 1
  default build bit-exactness first).
- **Mode C (Read-Only C-Port Co-Verification)**: User-edited `firmware-port/`
  (read-only for agents) alongside default assembly, checking staged `.temp/`
  compile validity and 3-level soundness (`CPU-107`, `CPU-118`, combined).

## 2. Nested Loop Pseudocode (Loop 0 -> Loop 3)

```text
Loop0():
  write charter -> emulator/.temp/investigations/<yyyymmdd>-<slug>/charter.md
  load static truth (firmware-mod/, original-firmware-binaries/, manuals)
  derive H-01..H-n with MQ-1..MQ-4 and perspective-explicit predictions
  author missing POIs/markers (D-OBS) -> validate queue -> save hypotheses.yaml

Loop1(queue):
  for H in topological_sort(queue):
    k = 1; same_class_streak = 0; last_class = None
    while true:
      if k > 6: H.verdict = BLOCKED; escalate(H); break
      record = RunLoop2Iteration(H, k); write iterations/<H.id>-k<k>.yaml
      if record.all_matched and record.zero_edits_since_prev:
        write_regression_test(H); assert_cumulative_subset(H-01..H)
        H.verdict = classify_terminal(H); append_ledger(H); break
      if record.all_matched:
        k += 1; continue  # mandatory R-ZERO-EDIT-EXIT re-run
      div = record.divergence_class
      if div == D-IRR: H.verdict = DISPROVEN; append_ledger(H); break
      same_class_streak = (div == last_class) ? same_class_streak + 1 : 1
      last_class = div
      if same_class_streak >= 3: run_step_back_protocol(H, k)
      apply_single_corrective_action(div, record); k += 1

Loop3(closed):
  run Debugger.Tests + Architecture.Tests + DiagnosticLauncher scenarios
  confirm git diff -- "*.xaml" "*.xaml.cs" is empty & 0x7F19/0x4674 intact
  promote ledger.md
```

## 3. Divergence Classes & Triage Tree

| Class | Symptom | Allowed Single Action |
| --- | --- | --- |
| **`D-REACH`** | Target POI not reached (`TimeoutException`, spin, halt) | Adjust stimulus or documented initial fixture only (no RAM pokes) |
| **`D-OBS`** | Reached, missing marker/capture | Author POI/marker in `firmware-mod/` + validate + bit-exact build |
| **`D-EMU`** | Firmware right, emulator bus/device/kinematics diverges | Fix C# emulator code (never `.xaml`/`.xaml.cs`) |
| **`D-MOD`** | Mode B feature-flagged firmware diverges from spec | Fix behind feature flag; preserve Step 1 bit-exact default build |
| **`D-MAP`** | `UnmappedBusAccessRecord` or undescribed Category A/B/C gap | Promote slice in `MemoryMap*` & sync `firmware-mod/` `.x68` |
| **`D-HYP`** | Unmodified firmware consistently behaves differently | Revise claim/predictions -> `REVISED_AND_CONFIRMED` after clean pass |
| **`D-TOOL`** | DSL, snapshot, or CLI defect | Fix diagnostic tooling; re-run unchanged hypothesis |
| **`D-IRR`** | Contradicts firmware and manual irrecoverably | Stop; emit tripartite `DISPROVEN` proof |

## 4. Verdicts, Budgets & Non-Negotiable Rules

- **Verdicts**: `CONFIRMED`, `CONFIRMED_AFTER_ALIGNMENT`,
  `REVISED_AND_CONFIRMED`, `DISPROVEN`, `BLOCKED` (non-terminal).
- **Budgets**: `3`-iteration same-class streak triggers step-back + Chain of
  Hindsight; `6` total iterations triggers `BLOCKED` escalation.
- **Rules**: `R-EVIDENCE`, `R-SPECIFIC`, `R-FAIL-CLOSED`, `R-PROGRESS`
  (intermediate + negative control), `R-PARITY`, **`R-NO-SYNTHETIC-STATE`**,
  `R-BUDGET`, `R-NO-BLIND-CHANGE`, **`R-ZERO-EDIT-EXIT`**, `R-MONOTONIC`,
  `R-FIRMWARE-IS-TRUTH`, `R-ID-CONTRACT`, `R-DUAL-LAYER`.
