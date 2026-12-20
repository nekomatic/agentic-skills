# Compose Desktop & IntelliJ Gotchas

## Compose Desktop (Bundled Jewel) Input

- **Trackpad pinch does not arrive in `detectTransformGestures`** on Compose Desktop (observed on macOS `runIde`). Implement zoom via `Ctrl` / `Cmd` + mouse wheel (`PointerEventType.Scroll`):

```kotlin
Modifier.pointerInput(Unit) {
    awaitPointerEventScope {
        while (true) {
            val e = awaitPointerEvent()
            if (e.type == PointerEventType.Scroll &&
                (e.keyboardModifiers.isCtrlPressed || e.keyboardModifiers.isMetaPressed)
            ) {
                val dy = e.changes.first().scrollDelta.y
            }
        }
    }
}
```

- Read modifier keys on tap via `LocalWindowInfo.keyboardModifiers.isShiftPressed`.

## Android Studio vs IntelliJ Build-Number Skew

- `intellijIdea("2026.1")` resolves to base `IU-261.22158.x`, while Android Studio Quail resolves to `AI-261.23567.x`. Even with `sinceBuild=261`, verify real AS `runIde` behavior interactively to catch AS-bundled plugin interactions and build-number skew.

## Rejected Rendering Alternatives

- Rejected **JCEF + Mermaid** (fails on JCEF-less environments), **bundled PlantUML jar** (heavy), and **`mermaid-cli`** (requires Node + Chromium). Draw diagrams directly on Compose `Canvas`.
- Standardized on **standalone Jewel + `renderComposeScene`** instead of plain Swing or `Graphics2D` previews so themes match the real IDE.

## Headless Preview Non-ASCII / CJK Fonts

- On macOS, `renderComposeScene` + standalone Jewel (`-Dskiko.renderApi=SOFTWARE`) falls back to OS fonts. On bare Linux CI containers without CJK fonts (e.g., missing `fonts-noto-cjk`), non-ASCII text renders as tofu boxes while alpha/filename gates still pass. Prefer English labels in diagrams/snapshots or bundle a font in preview resources.

## Golden Snapshots vs OS Differences

Rendering is byte-deterministic **only on the same OS/Skiko/font stack**. Choose one policy before committing the first golden:

| Policy | How It Works | Best For |
| --- | --- | --- |
| Generate goldens on CI OS | Run `updatePreview` in CI/container, commit CI artifacts; use local runs for gallery inspection only | CI-gated VRT |
| Verify render-only in CI | CI runs `updatePreview` (no-crash + auto-gates); `verifyPreview` runs locally on one team OS | Single-OS teams |
| Per-OS golden directories | Store `snapshots/preview/<os>/` and switch path in `PreviewMain.kt` | Multi-OS VRT |

## IDE Project Model: Duplicate `srcDir` Content Roots

- **Never point two Gradle source sets at the same directory via `kotlin.srcDir(...)`**. Gradle compiles it, but IntelliJ assigns each content root to only one module (`main`), causing `preview` references to appear unresolved in the IDE (and if pointing inside another source set's root, subpackages vanish from indexing).
- **Fix**: Keep shared code in a top-level sibling (`src/shared/kotlin`) and copy it via a Gradle `Sync` task into `build/generated/sources/<sourceSet>/kotlin` (`setup-preview.md`). Verify with `get_file_problems` ("File is outside project content roots").

## Build & Test Classpath Traps

- **Duplicate `shared` classes on test classpath**: `testImplementation(sourceSets["preview"].output)` puts `src/shared` on both `main` and `preview` outputs. Keep pure UI-independent logic in `src/main`, or split `PreviewChecks` into its own `previewChecks` source set.
- **Stale sandbox jars**: `.intellijPlatform/sandbox/.../plugins-test/.../lib/` retains jars from prior runs. Exclude `.intellijPlatform/` and `build/` when grepping for deleted classes (`git grep`).
- **Gitignore**: Ensure `build/`, `.gradle/`, `.intellijPlatform/`, `.kotlin/`, and `.local/` are in `.gitignore` before the first build.

## Quick Gotcha Index

| Trap | Primary Reference |
| --- | --- |
| `intellijIdeaCommunity` unresolvable / plugin version conflict | `setup-basics.md` |
| Duplicate compile / unused sample warnings | `setup-preview.md` |
| AA returns error types on broken code / `shortName` fragility | `analysis-api-testing.md` |
| Unrelated logged errors / non-hermetic clean test runs | `analysis-api-testing.md` |
| `Stubs index... stale file ids` (`addFileToProject` overuse) | `analysis-api-testing.md` |
| Transparent corner PNGs / stale managed gallery outputs | `headless-preview.md` |
| `HorizontalSplitLayout` invisible in single `renderComposeScene` | `headless-preview.md` |
| Magenta placeholder icons (`:icons` dependency missing) | `headless-preview.md` |
| `Read access is allowed from inside read-action only` / `runCatching` swallowing cancellation | `ide-integration.md` |
| Stale `remember` state / dumb mode / missed VFS invalidation | `ide-integration.md` |
| Driver XPath cannot see inside `ComposePanel` / standalone build CI gate | `driver-smoke.md` |
