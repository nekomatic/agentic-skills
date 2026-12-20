# Verification Ledger: <Investigation Title>

- **Charter**: `<slug>`
- **Firmware Baselines**: `CPU-107` v3.11 (`0x7F19`), `CPU-118` v1.52 (`0x4674`) -- 100.000% bit-exact unmodified
- **Chassis Preset**: `Betacam_2Vtr_6Bin` (`2` bottom VTRs + `6` top bin units)
- **Zero-Synthetic-State Verified**: All `CONFIRMED*` rows run organically without `SetCpu107State` / `SetCpu118State` pokes.
- **UI Wiring Read-Only Verified**: `git diff -- "*.xaml" "*.xaml.cs"` empty.

## Verdict Summary

| ID | Claim | Verdict | Key POI Anchors | Perspectives Verified | Regression Test / Artifact | Notes |
|---|---|---|---|---|---|---|
| `H-01` | `<claim summary>` | `PENDING` | `CPU107_...`, `CPU118_...` | `Cpu107Mem*`, `Cpu118Mem*`, `ViewModel` | `<TestClass.TestMethod>` | -- |

## Loop 3 Cumulative Gate

- `FlexicartEmu.V2.Debugger.Tests`: pending
- `FlexicartEmu.V2.CPU107.Architecture.Tests`: pending
- `FlexicartEmu.V2.CPU118.Architecture.Tests`: pending
- `DiagnosticLauncher` scenario parity: pending
- Memory cartography (`UnmappedAccesses == 0` / undescribed runs triaged): pending
- Firmware bit-exactness (`0x7F19` & `0x4674`): pending
