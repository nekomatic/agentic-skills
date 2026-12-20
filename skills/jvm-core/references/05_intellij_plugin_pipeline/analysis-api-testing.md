# Analysis API Functional Testing (Core Correctness Axis)

Test annotation-analyzing frontends (such as `@YourSpec`) headlessly on `BasePlatformTestCase` fixtures using the **Kotlin Analysis API (AA / K2)**. Instead of testing Swing/Compose panels directly, decompose and assert the pure logic (`AA -> model -> IR -> navigation target`).

Canonical example files: `example/src/test/kotlin/com/example/intellijplugindev/AnalysisTestBase.kt` (`ignoreUnrelatedLoggedErrors` / `runReadActionBlocking`), `AnalysisApiSmokeTest.kt`, and `ExampleToolWindowRegistrationTest.kt` (`ToolWindowEP.EP_NAME`). Generate via `scripts/scaffold.sh` rather than rebuilding from snippets.

## Base Recipe

```kotlin
@OptIn(KaAllowAnalysisOnEdt::class)
internal class MySpecAnalysisTest : BasePlatformTestCase() {

    override fun tearDown() = ignoreUnrelatedLoggedErrors { super.tearDown() }

    fun testResolvesAnnotation() {
        myFixture.addFileToProject("com/example/spec/Annotations.kt", ANNOTATION_STUB)
        val ktFile = myFixture.configureByText("SampleState.kt", SAMPLE_SRC) as KtFile
        val sampleState = ktFile.declarations.filterIsInstance<KtClass>().first { it.name == "SampleState" }

        runReadActionBlocking {
            allowAnalysisOnEdt {
                analyze(sampleState) {
                    val yourSpec = sampleState.symbol.annotations.firstOrNull {
                        it.classId?.asFqNameString() == "com.example.spec.YourSpec"
                    } ?: error("@YourSpec not found")
                    val initialArg = yourSpec.arguments.firstOrNull { it.name.asString() == "initial" }?.expression
                    val names = (initialArg as? KaAnnotationValue.ArrayValue)?.values?.mapNotNull { v ->
                        (v as? KaAnnotationValue.ClassLiteralValue)?.let { (it.type as? KaClassType)?.classId?.asFqNameString() }
                    }.orEmpty()
                    assertTrue(names.any { it.endsWith("Loading") })
                }
            }
        }
    }
}
```

- `runReadActionBlocking` (replacing deprecated `runReadAction` in 261) and `ignoreUnrelatedLoggedErrors` live in `AnalysisTestBase.kt`.
- **Force K2**: Set `tasks.test { systemProperty("idea.kotlin.plugin.use.k2", "true") }` and `<supportsKotlinPluginMode supportsK2="true"/>` in `plugin.xml` (`setup-basics.md`).
- **Read action + EDT**: Tests run on EDT, so wrap with `runReadActionBlocking { allowAnalysisOnEdt { analyze(...) } }`. Production background analysis must use `ReadAction.nonBlocking` (`ide-integration.md`).

## Generic Annotation Type Arguments (`@YourGenericAnno<A>`)

`KaAnnotation` does not expose type arguments directly. Resolve the PSI `typeReference` inside `analyze { typeRef.type }`:

```kotlin
val yourGenericAnno = content.annotationEntries.first { it.shortName?.asString() == "YourGenericAnno" }
val typeArgRef = (yourGenericAnno.typeReference?.typeElement as? KtUserType)
    ?.typeArgumentList?.arguments?.firstOrNull()?.typeReference ?: error("Missing type argument in PSI")
analyze(content) {
    val classId = (typeArgRef.type as? KaClassType)?.classId?.asFqNameString()
}
```

## Fixture Annotation Stubs

- Because the plugin module has no compile dependency on runtime annotations, embed **annotation stubs** as fixture source files matching the exact FQN for `classId` checks.
- **Distinguish spike stubs from parity fixtures**: Minimal handwritten stubs often diverge from runtime (`Unit::class` vs `Nothing::class`, `KClass<*>` vs `KClass<out State>`, `@Retention(SOURCE)`, `@Repeatable`, generic bounds). Use a shared parity fixture synced with runtime definitions for production tests.
- Default light-fixture stdlib already resolves `KClass` without extra stdlib jars.
- Keep `addFileToProject` calls minimal to avoid `Stubs index... stale file ids` on shutdown (inline markers in the target file).

## Harness Pitfalls

- **Do not promote unrelated logged errors to failures**: Bundled plugins in IU (e.g., Vue LSP) can emit VFS listener initialization errors during `tearDown`. Wrap `tearDown` with `LoggedErrorProcessor` (`AnalysisTestBase.ignoreUnrelatedLoggedErrors`).
- **Tighten substring matching for production**: Broad substring matching (`Vue` / `Lsp`) can hide real implementation bugs if an error message happens to contain those tokens. In production, match exact logger category + exception class + message prefix, log suppressed counts, and delegate all others to `super.processError(...)`.
- **Non-hermetic test runner**: Uncached tests can fail sporadically on bundled-plugin index/storage init. Verify with multiple clean runs (`--rerun-tasks --no-build-cache --no-daemon`) and separate infra failures from assertion failures.

## AA / PSI Resilience on Broken Code

- **AA returns error types instead of throwing** while the user is editing broken code. Avoid `mapNotNull` silently dropping unresolved entries; model `Resolved / Unresolved / Missing` explicitly and set `model.degraded = true`.
- **Avoid brittle PSI `shortName` regexes** beyond initial scaffolding; verify targets by AA `classId`/FQN (including typealias supertypes).
- **Match normalization contracts** (e.g., empty array/omission defaults) across runtime, KSP, and IDE frontend via shared structural parity tests.

## Assertion Checklist (Pure Logic Only)

1. `initial` resolution starts from `[*]` as expected.
2. State transitions match the expected transition table.
3. Reachability detects unreachable states.
4. **Node-to-source**: `SmartPsiElementPointer.element` resolves to the expected `KtClass` (no need to invoke `NavigationUtil`).
5. Degraded fallback: broken `.kt` input falls back to PSI `simpleName` or an error-panel state without crashing.
