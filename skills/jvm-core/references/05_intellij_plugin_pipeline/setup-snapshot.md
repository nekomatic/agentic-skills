# Snapshot (VRT Golden) Wiring

Visual Regression Test (VRT) layer over `setup-preview.md` PNGs using byte-deterministic rendering on the same OS. See `headless-preview.md` for the daily verify-first workflow.

## Golden Storage & `updatePreview` / `verifyPreview`

| Task | Mode | Effect on `snapshots/preview` |
| --- | --- | --- |
| `./gradlew updatePreview` | `update` | Renders PNGs, writes gallery `build/preview/index.html`, and overwrites `snapshots/preview/*.png` |
| `./gradlew verifyPreview` | `verify` | Renders PNGs and diffs against `snapshots/preview/*.png`; exits non-zero on changed/new/missing -> writes `build/preview/report/index.html` |

- Commit `snapshots/preview/*.png` as the regression baseline.
- Wire `./gradlew -p <plugin-module> verifyPreview` explicitly in root/CI because the plugin is a standalone Gradle build.
- Pick a golden OS policy before committing the first golden (`gotchas.md`).

## Automated Output Gates & Unit Testing

- `PreviewMain` / `PreviewChecks` enforce:
 - **Opaque corner check (`alpha == 255`)** via `PreviewChecks.transparentCornerPngs` so transparent backgrounds never hide dark strokes/headers.
 - **Pre-clean managed outputs** (`preview-*.png`, `index.html`) and exact expected filename-set parity.
- Expose compiled `preview` classes to unit tests via `testImplementation(sourceSets["preview"].output)` (without adding standalone Compose dependencies to `test`, avoiding double-loading against bundled Compose) as demonstrated in `PreviewOutputGateTest.kt`.
