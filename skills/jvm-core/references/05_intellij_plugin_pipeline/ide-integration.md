# IDE Integration (Tool Window, Compose Host, Editor Tracking, Navigation & Lifecycle)

## 1. Tool Window & Compose (Jewel) Host

- Implement `ToolWindowFactory` + `DumbAware` and register `<toolWindow anchor="right"...>` in `plugin.xml`.
- Host Compose UI via **`ToolWindow.addComposeTab("...") {... }`** (wraps `JewelComposePanel` + `enableNewSwingCompositing`). Share the inner Composable with `preview` (`headless-preview.md`).
- Canonical files: `example/src/main/kotlin/com/example/intellijplugindev/ExampleToolWindowFactory.kt` and `example/src/shared/kotlin/com/example/intellijplugindev/ui/ExampleToolWindowContent.kt`.

## 2. `plugin.xml` Registration

- Declare `<depends>com.intellij.modules.platform</depends>`, `<depends>org.jetbrains.kotlin</depends>`, `<supportsKotlinPluginMode supportsK2="true"/>`, and `<dependencies><module name="..."/></dependencies>` matching Gradle `bundledModule(...)` entries (`setup-basics.md`).
- For gutter icons, register `<codeInsight.lineMarkerProvider language="kotlin".../>` and attach markers to **leaf elements** (`KtClass.nameIdentifier` or `calleeExpression...referencedNameElement`) inside `collectSlowLineMarkers`, caching per `KtFile` via `CachedValuesManager`.

## 3. Editor Tracking (Selection & Edits)

- Track selection via message bus **`FileEditorManagerListener#selectionChanged`**.
- Debounce edit tracking via **`MergingUpdateQueue` / `Alarm`** (~200ms) with `(VirtualFile, modStamp)` caching.
- **Broad invalidation**: include **dependency / project modification trackers** (not just selected-file `modStamp`) so external `typealias`es, referenced types, and index updates trigger refreshes automatically.

## 4. Navigation (Node / Line to Source)

- Keep a PSI-agnostic `SourceAnchor` in the domain model and resolve it via `PsiSourceAnchor` wrapping `SmartPsiElementPointer<out KtElement>`.
- Extract Compose canvas hit-testing into pure JUnit-tested logic (`offset / renderZoom` back to pre-scale pixel coordinates) and read modifier keys with `LocalWindowInfo.keyboardModifiers.isShiftPressed`.

## 5. PSI Text Insertion (Code Generation) & Threading

- Separate pure code generation (`shared` / `src/test`) from PSI side effects (`main`).
- Wrap insertion in a single **`WriteCommandAction`** (one undo step): `KtPsiFactory` -> `ShortenReferences` / `ImportInsertHelper` -> `reformat` -> `navigate(true)`.
- **Keep all PSI reads and writes inside `WriteCommandAction`** (or `ReadAction` for post-insert `canNavigate`) to avoid `Read access is allowed from inside read-action only` on EDT.
- `@Retention(SOURCE)` annotations are visible as long as the applied declaration and helper declarations compile in the same source set/module (they can live in sibling `.kt` files).

## 6. Controller Lifecycle (Stale Races, Dumb Mode & Visibility)

- **Stale race guard**: invalidate the current generation on schedule (before debounce) and check selected file identity before applying results.
- **Dumb mode & visibility**: cancel in-flight jobs and clear caches on `enteredDumbMode`, re-analyze on `exitDumbMode`, and bind listeners to a child `Disposable` active only while the tool window is visible.

## 7. Performance & Threading Traps

- Never run heavy lowering/layout synchronously inside Compose `remember`; run cancellable background jobs (`ReadAction.nonBlocking.coalesceBy(this).expireWith(...).finishOnUiThread(...)`) with a generation token.
- Move pure computation outside read actions where possible so non-blocking read actions can yield to typing/write actions.
- **Never use Kotlin `runCatching`** around platform/coroutine work: it catches `Throwable` and swallows **`ProcessCanceledException`**, `OOM`, and `StackOverflowError`. Catch only recoverable `Exception`s and rethrow `CancellationException` / `ProcessCanceledException` / `VirtualMachineError`.
- Use `LazyColumn` instead of `Column + verticalScroll + forEach` for large tables.

## 8. Live-Update Stale State Bug

- Keying Compose `remember` solely by state name freezes stale models on re-analysis of the same name. Update state via `updateStores` (preserving selection/zoom/focus when structurally unchanged).
