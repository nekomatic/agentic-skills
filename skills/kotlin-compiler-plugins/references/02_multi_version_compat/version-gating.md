# Capability Flags & Test Self-Skip

## Contents

- [Why Capability Flags Are Needed](#why-capability-flags-are-needed)
- [Design Principles](#design-principles)
- [Example: `supportsFirCheckers`](#example-supportsfircheckers)
- [Example: Platform-Aware Flag (`supportsKlibCrossModuleHint`)](#example-platform-aware-flag-supportsklibcrossmodulehint)
- [Test Self-Skip (Matching Capability Flags)](#test-self-skip-matching-capability-flags)
- [Checklist (Adding a New Flag)](#checklist-adding-a-new-flag)

## Why Capability Flags Are Needed

API shims alone cannot cover every Kotlin version difference:

1. **Newly introduced classes** -- e.g., `FirNamedFunction` became available in Kotlin 2.3.20. Merely holding a field of type `Set<FirDeclarationChecker<FirNamedFunction>>` causes the JVM classloader to throw `NoClassDefFoundError` on 2.3.10 and earlier, crashing **plugin startup itself**.
2. **Unstable extension points** -- `FirDeclarationGenerationExtension.getTopLevelClassIds` stabilized in 2.3.20; earlier signatures fluctuated and could crash on registration.
3. **Incremental compilation bugs** -- KT-82395 (stale top-level declarations in KLIB IC cache) was fixed in 2.3.21+. On 2.3.20 the FIR generator works, but KLIB cross-module references break.

These are not "different method signatures" but "**whether this capability is safe to use**". Expose them as boolean capability flags on `CompatContext`.

## Design Principles

1. **Name flags as `supportsXxx`** verb phrases describing the capability.
2. **Always include an `Implementations:` true/false table in KDoc** so support thresholds are obvious at a glance.
3. **Do not provide a default implementation** -- require explicit overrides in each compat module (avoiding accidental inheritance bugs when delegation chains grow).
4. **In main code, skip extension registration based on the flag** -- never register and wrap in `try-catch` (the JVM verifier fails during class loading).
5. **Split flags along platform axes when needed** -- e.g., separate `supportsFirHintGeneration` (shared) from `supportsKlibCrossModuleHint` (additional KLIB constraint).

## Example: `supportsFirCheckers`

```kotlin
public interface CompatContext {
    /**
     * Returns whether the runtime Kotlin compiler exposes the
     * `org.jetbrains.kotlin.fir.declarations.FirNamedFunction` declaration class -- i.e.
     * whether `PreviewLabFirCheckersExtension` (`FirAdditionalCheckersExtension` whose
     * `simpleFunctionCheckers` field is typed `Set<FirDeclarationChecker<FirNamedFunction>>`)
     * can be loaded without `NoClassDefFoundError` at plugin startup.
     *
     * `FirNamedFunction` was introduced in Kotlin 2.3.20 (it superseded the `FirSimpleFunction`
     * type as the parameterization for `simpleFunctionCheckers`). Earlier Kotlin versions
     * (2.1.x / 2.2.x / 2.3.0-2.3.10) ship a different class hierarchy and the JVM classloader
     * fails fast when it sees the `FirNamedFunction` type reference inside our checker class.
     *
     * Without this gate, the entire compiler plugin fails to start on those Kotlin versions --
     * even for tests / production code that have no need for the checkers.
     *
     * The checker logic itself is functionally optional: validation also happens at IR-pass
     * time, which catches the same constraint violations on Kotlin versions where the FIR
     * checker is skipped. Skipping the checker registration on pre-2.3.20 therefore degrades
     * only the IDE-side red-squiggly experience (errors still fire at compile time).
     *
     * Implementations:
     * - `compat-k210` / `compat-k222` / `compat-k2220` / `compat-k230` -> `false`
     * - `compat-k2320` (Kotlin 2.3.20+) / `compat-k2321` / `compat-k240_beta2` -> `true`
     */
    public fun supportsFirCheckers(): Boolean
}
```

Main implementation side:

```kotlin
class PreviewLabFirExtensionRegistrar(private val config: PluginConfig) : FirExtensionRegistrar() {
    override fun ExtensionRegistrarContext.configurePlugin() {
        val compat = CompatContext.load()
        +::PreviewLabFirBuiltIns
        +::HintEntriesProvider
        +::PreviewLabFirStatusTransformerExtension

        if (compat.supportsFirCheckers()) {
            +::PreviewLabFirCheckersExtension       // gated
        }
        if (compat.supportsFirHintGeneration() && config.collectPreviewsEnabled) {
            +::PreviewHintFirGenerator               // gated
        }
    }
}
```

## Example: Platform-Aware Flag (`supportsKlibCrossModuleHint`)

When a feature works on JVM/Android from 2.3.20+ but must wait for 2.3.21+ on JS/Wasm/iOS:

```kotlin
public interface CompatContext {
    /**
     * Returns whether `IrPluginContext.referenceFunctions(...)`-based cross-module hint
     * discovery is **safe to use on KLIB targets** (JS / Wasm / iOS / native).
     *
     * On JVM / Android this works on every Kotlin version that supports
     * [supportsFirHintGeneration] (= 2.3.20+). On KLIB-based targets, the
     * `referenceFunctions` walk only became safe after KT-82395 was fixed in
     * Kotlin 2.3.21 / 2.4.0-Beta2+.
     *
     * Callers should be platform-aware:
     * - JVM / Android -> `supportsFirHintGeneration()` is sufficient
     * - KLIB target -> also requires this flag to be `true`
     *
     * Implementations:
     * - `compat-k210` / `compat-k222` / `compat-k2220` / `compat-k230` / `compat-k2320` -> `false`
     * - `compat-k2321` / `compat-k240_beta2` -> `true`
     */
    public fun supportsKlibCrossModuleHint(): Boolean
}
```

Call site (IR pass):

```kotlin
class PreviewLabIrGenerationExtension(private val config: PluginConfig) : IrGenerationExtension {
    override fun generate(moduleFragment: IrModuleFragment, pluginContext: IrPluginContext) {
        val compat = CompatContext.load()
        val isKlibTarget = pluginContext.platform.requiresKlibIcSafetyForCrossModuleHint()

        val crossModuleSafe = compat.supportsFirHintGeneration() &&
            (if (isKlibTarget) compat.supportsKlibCrossModuleHint() else true)

        if (crossModuleSafe) {
            // Enable collectAllModulePreviews()
        } else {
            // Restrict to collectModulePreviews() (current module only)
            // Optionally emit a user-facing warning
        }
    }
}
```

## Test Self-Skip (Matching Capability Flags)

When running all Kotlin versions in CI with `fail-fast: false`, let each test **self-skip** on versions where it cannot run. Prefer in-test self-skip over matrix-level `if:` exclusions so local runs behave identically.

Add `isAtLeast(...)` on `KotlinToolingVersion`:

```kotlin
fun KotlinToolingVersion.isAtLeast(major: Int, minor: Int, patch: Int): Boolean =
    this >= KotlinToolingVersion(major = major, minor = minor, patch = patch, classifier = null)
```

In the test base class:

```kotlin
abstract class CompilerPluginTestBase : FunSpec() {
    protected val currentKotlin: KotlinToolingVersion = run {
        val v = System.getProperty("test.kotlin.version") ?: "0.0.0"
        KotlinToolingVersion(v)
    }

    protected fun TestScope.skipIfBefore(major: Int, minor: Int, patch: Int) {
        if (!currentKotlin.isAtLeast(major, minor, patch)) {
            // Skip test via Kotest
            this@CompilerPluginTestBase.config(enabled = false)
        }
    }
}

class CrossModuleAggregationKlibTest : CompilerPluginTestBase({
    test("collectAllModulePreviews works across KLIB modules") {
        skipIfBefore(2, 3, 21)
        // ... actual assertion
    }
})
```

When invoked via `./scripts/compiler-plugin-test.sh 2.3.20`, the test self-skips and shows as `skipped` in the Kotest report.

## Checklist (Adding a New Flag)

- [ ] Name uses a `supportsXxx` verb phrase.
- [ ] KDoc includes an `Implementations:` section stating true/false per compat module.
- [ ] KDoc explains **why** the flag is needed (e.g., NCDFE at class load, KT-xxxxx fix version).
- [ ] KDoc explains **degradation behavior** when false (e.g., FIR checker skipped, IR pass still validates).
- [ ] Each compat module overrides explicitly (no interface default).
- [ ] Main code checks the flag **before** registering the extension.
- [ ] Test base class provides a matching self-skip helper (`skipIfBefore(...)`).
