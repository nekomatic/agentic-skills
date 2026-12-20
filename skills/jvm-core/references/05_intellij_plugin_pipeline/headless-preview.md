# Headless Visual Verification (`renderComposeScene` + Standalone Jewel + VRT)

Render Jewel/Compose UI to PNG **without launching an IDE** so agents can inspect layouts visually and enforce byte-deterministic Visual Regression Test (VRT) golden gates on the same OS.

Canonical example files: `example/src/preview/kotlin/com/example/intellijplugindev/preview/PreviewMain.kt`, `PreviewChecks.kt`, and `example/build.gradle.kts` (`updatePreview` / `verifyPreview`).

## Core Recipe

```kotlin
@file:OptIn(InternalComposeUiApi::class)
System.setProperty("java.awt.headless", "true")
System.setProperty("skiko.renderApi", "SOFTWARE")

val image = renderComposeScene(width = w, height = h) {
    IntUiTheme(isDark = dark) {
        // Paint full background so transparent-corner alpha gate passes
        Box(Modifier.fillMaxSize().background(JewelTheme.globalColors.panelBackground)) {
            PluginToolWindowContent(model)
        }
    }
}
File(out).writeBytes(image.encodeToData(EncodedImageFormat.PNG)!!.bytes)
```

- Host the **exact same Composable** in the real plugin via `addComposeTab` (`ide-integration.md`); only the theme wrapper differs.
- Gradle needs `previewImplementation(compose.desktop.currentOs)` + standalone Jewel (`uiTestJUnit4` is not needed; see `setup-preview.md` and `setup-snapshot.md`).

## Gradle Tasks (`updatePreview` / `verifyPreview`)

| Task | Mode | Behavior |
| --- | --- | --- |
| `./gradlew updatePreview` | `update` | Renders all PNGs -> writes `build/preview/index.html` -> overwrites `snapshots/preview` goldens |
| `./gradlew verifyPreview` | `verify` | Renders all PNGs -> compares against goldens; exits non-zero on changed/new/missing -> writes `build/preview/report/index.html` |

## Recommended Workflow (Verify First, Update Only After Approval)

`snapshots/preview/*.png` is the committed regression baseline. **Never overwrite goldens before verifying**:

1. Run `./gradlew verifyPreview` before editing to confirm a clean baseline (isolate any pre-existing drift or OS/JBR drift first).
2. Implement changes.
3. Run `./gradlew verifyPreview`; on diff, inspect `build/preview/report/index.html` visually (overlap, clipping, colors, label collisions, layout). Inspect all changed PNGs, not just 1-2.
4. Fix issues and repeat step 3 until clean visually.
5. Request human sign-off and always provide the report path (`build/preview/report/index.html`).
6. **Only after human approval**, run `./gradlew updatePreview` and commit the updated `snapshots/preview/*.png` goldens.
7. When fanning out PNG visual checks to subagents, batch **10-15 images per agent** to avoid duplicate reads.

## Automated Gates (Eliminate Subjective Self-Checks)

- **Transparent corner check**: Without a full `panelBackground` box, PNGs have transparent backgrounds that hide dark lines/headers in dark viewers. Assert `alpha == 255` on all four corners (`PreviewChecks.transparentCornerPngs`).
- **Pre-clean managed outputs**: Delete old `preview-*.png` / `index.html` before rendering and assert exact expected filename-set parity so deleted scenarios cannot linger.
- **Mechanical geometry checks**: Assert deterministic constraints in unit tests (e.g., polyline vertex count == 2, zero bounding-box overlap).

## Known Limits

- **`HorizontalSplitLayout` (and `layoutCoordinates`-dependent splits)** do not render in a single `renderComposeScene` frame; render each sub-panel separately in preview and check split behavior in `runIde`.
- **Animations / timed focus**: Inject fixed values (e.g., static pulse intensity or focus selection) for deterministic preview frames.
- **Bundled vs standalone Jewel drift**: Periodically verify against `runIde` / Android Studio.
- **Icons**: Add `com.jetbrains.intellij.platform:icons` to `previewImplementation` when using `AllIconsKeys` (otherwise icons render as magenta placeholders).

## Preview Matrix Scenarios

Cover both nominal and degraded/edge cases: narrow width (`300-340px`), degraded banner, render error, open dropdown, zoom `50%`/`250%`, dark-theme empty/indexing state, long overflowing names, and unreachable states.
