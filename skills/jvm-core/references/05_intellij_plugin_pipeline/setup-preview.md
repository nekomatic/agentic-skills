# Preview Build Wiring (Headless PNG Rendering)

Gradle wiring for `renderComposeScene` headless PNG generation (`example/build.gradle.kts`: `sourceSets {}`, `previewImplementation`, `registerPreviewTask`). See `headless-preview.md` for workflow and `setup-snapshot.md` for VRT golden gates.

## Source Set Sharing (`src/shared/kotlin`)

- Compile shared UI Composables in both `main` (bundled Jewel) and `preview` (standalone Jewel).
- **Point `kotlin.srcDir("src/shared/kotlin")` ONLY from `main`**. For `preview`, copy via a Gradle `Sync` task (`syncPreviewSources` -> `build/generated/sources/preview/kotlin`) and mark it via `idea.module.generatedSourceDirs` so IntelliJ does not drop content roots (`gotchas.md`).
- **Keep `src/shared/kotlin` minimal**: place only Composables and their view models/layout helpers in `shared`. Keep pure UI-independent logic (lowering, hit-testing, formatting) in `src/main` so it is not compiled twice or duplicated on the test classpath.
- Verify unused-symbol warnings with `get_file_problems` rather than guessing.

## Preview Dependencies & `JavaExec` Tasks

- Add `org.jetbrains.compose` and `org.jetbrains.kotlin.plugin.compose` to `plugins {}`.
- In `previewImplementation`: `compose.desktop.currentOs`, `org.jetbrains.jewel:jewel-int-ui-standalone:<jewel>-<jewelForIde>`, and `com.jetbrains.intellij.platform:icons:<jewelForIde>` (for `AllIconsKeys`).
- Register `updatePreview` (`args("update")`) and `verifyPreview` (`args("verify")`) as `JavaExec` tasks running `<pkg>.preview.PreviewMainKt` with `-Djava.awt.headless=true` and `-Dskiko.renderApi=SOFTWARE`.
- Outputs write to `build/preview/preview-<scenario>-<theme>.png` and `build/preview/index.html`.
