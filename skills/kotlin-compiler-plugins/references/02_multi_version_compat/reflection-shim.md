# Reflection-Based Shim (Absorbing Small Diffs Without a New Compat Module)

## When to Use

Even patch releases of Kotlin compiler APIs occasionally change **bytecode-level API shape**:

- `IrDeclarationOrigin.LOCAL_FUNCTION_FOR_LAMBDA` dispatch shape: in 2.3.0/2.3.10 it is `IrDeclarationOrigin.Companion.getLOCAL_FUNCTION_FOR_LAMBDA` (getter), whereas in 2.3.20+ it changed to a static field GET.
- `IrUtilsKt.getAnnotation(...)` return type: widened in Kotlin 2.4 from `IrConstructorCall?` to `IrAnnotation?`.
- An enum entry keeps the same source name, but its internal representation changes so direct bytecode references break.

These look **identical in Kotlin source**, yet bytecode compiled against one baseline throws `NoSuchMethodError` or `IncompatibleClassChangeError` on another Kotlin version.

Creating a new compat module for a single symbol is overkill. Place a small reflection-based resolver in the shared `compat/` SPI module instead.

## Guidelines

1. **Scope limited to 1 symbol / 1 enum entry / 1 method** -> reflection shim.
2. **Scope spans multiple methods or an entire extension** -> new compat module.
3. **When unsure, start with a reflection shim.** Promoting a shim to a compat module later is easy, whereas adding a compat module unnecessarily lengthens the delegation chain.

## Example: `IrDeclarationOriginCompat`

```kotlin
package me.tbsten.compose.preview.lab.compiler.compat

import org.jetbrains.kotlin.ir.declarations.IrDeclarationOrigin

/**
 * Resolves [IrDeclarationOrigin] enum entries across Kotlin patch versions.
 *
 * Why reflection: the dispatch shape of `IrDeclarationOrigin.<NAME>` differs across
 * 2.3 patches:
 * - 2.3.0 / 2.3.10: `Companion.getXxx()` (getter on the Companion object)
 * - 2.3.20+:        static field GET on the class itself
 *
 * Both forms exist for the same identifier from a Kotlin source perspective, but the
 * generated JVM bytecode differs. Compiling against one baseline and running on the
 * other surfaces `NoSuchMethodError`. Reflection lets us absorb the diff in one place
 * without spinning up a new compat module for a single enum entry shift.
 */
object IrDeclarationOriginCompat {
    val LOCAL_FUNCTION_FOR_LAMBDA: IrDeclarationOrigin by lazy {
        resolveOrigin("LOCAL_FUNCTION_FOR_LAMBDA")
    }

    val DELEGATE: IrDeclarationOrigin by lazy {
        resolveOrigin("DELEGATE")
    }

    private fun resolveOrigin(name: String): IrDeclarationOrigin {
        val clazz = Class.forName("org.jetbrains.kotlin.ir.declarations.IrDeclarationOrigin")

        // 2.3.20+: static field GET (some entries like DELEGATE live on IrDeclarationOriginImpl)
        runCatching {
            val field = clazz.getDeclaredField(name)
            field.isAccessible = true
            return field.get(null) as IrDeclarationOrigin
        }

        // 2.3.0 / 2.3.10: Companion.getXxx()
        runCatching {
            val companionField = clazz.getDeclaredField("Companion")
            companionField.isAccessible = true
            val companion = companionField.get(null)
            val getter = companion.javaClass.getMethod("get" + name.toCamelCase())
            return getter.invoke(companion) as IrDeclarationOrigin
        }

        // Fallback for Kotlin 2.4+ if moved onto IrDeclarationOriginImpl
        runCatching {
            val implClazz = Class.forName("org.jetbrains.kotlin.ir.declarations.impl.IrDeclarationOriginImpl")
            val field = implClazz.getDeclaredField(name)
            field.isAccessible = true
            return field.get(null) as IrDeclarationOrigin
        }

        error("Cannot resolve IrDeclarationOrigin.$name on this Kotlin version. " +
            "Please file a bug report.")
    }

    private fun String.toCamelCase(): String =
        split("_").joinToString("") { it.lowercase().replaceFirstChar(Char::uppercaseChar) }
}
```

Call site:

```kotlin
// Before (2.3.x baseline bytecode crashes on 2.3.0 / 2.4):
if (declaration.origin == IrDeclarationOrigin.LOCAL_FUNCTION_FOR_LAMBDA) { ... }

// After (works on all 2.3.x + 2.4):
if (declaration.origin == IrDeclarationOriginCompat.LOCAL_FUNCTION_FOR_LAMBDA) { ... }
```

## Example: `IrAnnotationCompat`

In Kotlin 2.4, `IrUtilsKt.getAnnotation(...)` widened its return type from `IrConstructorCall?` to `IrAnnotation?`. Bytecode compiled on 2.3 throws `IncompatibleClassChangeError` on 2.4.

```kotlin
object IrAnnotationCompat {
    /**
     * Walks [IrAnnotationContainer.annotations] directly to find an annotation by class FQN.
     *
     * Replaces direct usage of `IrUtilsKt.getAnnotation(FqName)` which has a different
     * bytecode signature between Kotlin 2.3 and 2.4 due to the `IrAnnotation` type
     * widening in 2.4.
     */
    fun getAnnotation(container: IrAnnotationContainer, fqName: FqName): IrConstructorCall? {
        return container.annotations
            .firstOrNull { call ->
                // Safe because `call.symbol.owner` return type is unchanged
                val symbol = (call as? IrConstructorCall)?.symbol ?: return@firstOrNull false
                symbol.owner.parentAsClass.fqNameWhenAvailable == fqName
            } as? IrConstructorCall
    }
}
```

## Naming Conventions

- 1 file = 1 shim object (avoid bloated grab-bag files).
- Filename: `IrXxxCompat.kt` / `FirXxxCompat.kt` (`<OriginalApiClass>Compat`).
- Inside the shim, try candidates in order with `runCatching` and throw an explicit `error("...")` if all fail.
- Document in KDoc **what changed in which Kotlin version and link `KT-xxxxx`** so future maintainers can tell when a shim can be deleted.

## Checklist

- [ ] Place the shim directly inside `compat/` (not inside a per-version `compat-kXX` module).
- [ ] Start KDoc with a 1-paragraph summary of what changed and in which Kotlin patch.
- [ ] Try multiple candidates with `runCatching`; throw an explicit error if all fail (no silent fallback).
- [ ] Test the shim against at least two Kotlin versions (e.g., 2.3.0 and 2.3.20 via kctfork).
- [ ] Record the shim under "Binary incompatibilities absorbed via reflection" in `docs/support-kotlin-versions.md`.
- [ ] Promote to a new compat module if scope grows (consider once a shim handles 5+ symbols).
