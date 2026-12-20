# `KotlinToolingVersion` with Maturity Comparison

## Contents

- [Motivation](#motivation)
- [Origin](#origin)
- [Implementation (Trimmed Version)](#implementation-trimmed-version)
- [Comparison Examples (Test Cases)](#comparison-examples-test-cases)
- [Impact on Factory Selection](#impact-on-factory-selection)
- [Recommended Property-Based Tests](#recommended-property-based-tests)

## Motivation

When selecting the `CompatContext.Factory` with the highest `minVersion <= current`, naive string or numeric `compareTo` breaks ordering for Beta/RC releases:

- `KotlinToolingVersion("2.4.0") > KotlinToolingVersion("2.4.0-Beta2")` (STABLE > BETA)
- `KotlinToolingVersion("2.4.0-RC2") > KotlinToolingVersion("2.4.0-RC1")` (higher RC number)
- `KotlinToolingVersion("2.4.0-Beta2") > KotlinToolingVersion("2.4.0-Beta1")` (same for Beta)
- `dev` / `SNAPSHOT` rank lowest

`KotlinToolingVersion` implements this maturity-aware ordering.

## Origin

Recommended adaptation from Metro's `compiler-compat/.../KotlinToolingVersion.kt` (Apache 2.0), trimmed for compat module selection logic.

## Implementation (Trimmed Version)

```kotlin
package me.tbsten.compose.preview.lab.compiler.compat

/**
 * Kotlin tooling version with maturity-aware comparison.
 *
 * Examples:
 * - "2.3.0", "2.3.21", "2.4.0-Beta2"
 * - "2.4.0-dev-2124"
 * - "2.3.0-RC", "2.3.0-RC2"
 */
public class KotlinToolingVersion(
    public val major: Int,
    public val minor: Int,
    public val patch: Int,
    public val classifier: String?,
) : Comparable<KotlinToolingVersion> {

    public val maturity: Maturity = run {
        val c = classifier?.lowercase()
        when {
            c == null || c.matches(Regex("""(release-)?\d+""")) -> Maturity.STABLE
            c == "snapshot" -> Maturity.SNAPSHOT
            c.matches(Regex("""rc\d*(-release)?(-?\d+)?""")) -> Maturity.RC
            c.matches(Regex("""beta\d*(-release)?(-?\d+)?""")) -> Maturity.BETA
            c.matches(Regex("""alpha\d*(-release)?(-?\d+)?""")) -> Maturity.ALPHA
            c.matches(Regex("""m\d+(-release)?(-\d+)?""")) -> Maturity.MILESTONE
            else -> Maturity.DEV
        }
    }

    public val isDev: Boolean get() = maturity == Maturity.DEV

    private val classifierNumber: Int? by lazy {
        classifier?.let { Regex("""(?:rc|beta|alpha|m)(\d+)""", RegexOption.IGNORE_CASE).find(it) }
            ?.groupValues?.get(1)?.toIntOrNull()
    }

    private val buildNumber: Int? by lazy {
        // Trailing number such as in "dev-2124".
        classifier?.let { Regex("""-(\d+)$""").find(it) }?.groupValues?.get(1)?.toIntOrNull()
    }

    /**
     * Compares two versions in the order: major -> minor -> patch -> [Maturity] -> classifier
     * number -> build number -> classifier string (tiebreaker).
     *
     * [Maturity] ordinal order (ascending): SNAPSHOT < DEV < MILESTONE < ALPHA < BETA < RC < STABLE
     */
    override fun compareTo(other: KotlinToolingVersion): Int {
        (this.major - other.major).takeIf { it != 0 }?.let { return it }
        (this.minor - other.minor).takeIf { it != 0 }?.let { return it }
        (this.patch - other.patch).takeIf { it != 0 }?.let { return it }
        (this.maturity.ordinal - other.maturity.ordinal).takeIf { it != 0 }?.let { return it }
        // For STABLE: a missing classifier ranks higher than "release-N".
        if (this.classifier == null && other.classifier != null) return 1
        if (this.classifier != null && other.classifier == null) return -1
        val a = classifierNumber ?: 0
        val b = other.classifierNumber ?: 0
        (a - b).takeIf { it != 0 }?.let { return it }
        val ab = buildNumber ?: 0
        val bb = other.buildNumber ?: 0
        (ab - bb).takeIf { it != 0 }?.let { return it }
        // Tiebreaker: compare classifier strings so compareTo == 0 stays consistent with equals
        val ac = this.classifier?.lowercase()
        val bc = other.classifier?.lowercase()
        if (ac != bc) return ac?.compareTo(bc ?: return 1) ?: -1
        return 0
    }

    override fun equals(other: Any?): Boolean = other is KotlinToolingVersion && compareTo(other) == 0

    override fun hashCode(): Int {
        var r = major
        r = 31 * r + minor
        r = 31 * r + patch
        r = 31 * r + (classifier?.lowercase()?.hashCode() ?: 0)
        return r
    }

    override fun toString(): String =
        if (classifier != null) "$major.$minor.$patch-$classifier" else "$major.$minor.$patch"

    public enum class Maturity { SNAPSHOT, DEV, MILESTONE, ALPHA, BETA, RC, STABLE }
}

public fun KotlinToolingVersion(versionString: String): KotlinToolingVersion {
    val base = versionString.substringBefore('-')
    val classifier = if ('-' in versionString) versionString.substringAfter('-') else null
    val parts = base.split('.')
    return KotlinToolingVersion(
        major = parts.getOrNull(0)?.toIntOrNull() ?: 0,
        minor = parts.getOrNull(1)?.toIntOrNull() ?: 0,
        patch = parts.getOrNull(2)?.toIntOrNull() ?: 0,
        classifier = classifier,
    )
}
```

## Comparison Examples (Test Cases)

```kotlin
KotlinToolingVersion("2.3.0")          > KotlinToolingVersion("2.3.0-Beta2")     // STABLE > BETA
KotlinToolingVersion("2.4.0-RC2")      > KotlinToolingVersion("2.4.0-RC1")       // higher RC number
KotlinToolingVersion("2.4.0-Beta2")    > KotlinToolingVersion("2.4.0-Beta1")     // higher Beta number
KotlinToolingVersion("2.4.0-dev-2124") > KotlinToolingVersion("2.4.0-dev-100")   // higher build number
KotlinToolingVersion("2.3.0")          > KotlinToolingVersion("2.3.0-release-1") // null classifier > non-null
KotlinToolingVersion("2.3.21")         > KotlinToolingVersion("2.3.20")          // patch
KotlinToolingVersion("2.4.0")          > KotlinToolingVersion("2.3.21")          // minor
```

## Impact on Factory Selection

```
Registered factories:
  compat-k230       minVersion="2.3.0"
  compat-k2320      minVersion="2.3.20"
  compat-k2321      minVersion="2.3.21"
  compat-k240_beta2 minVersion="2.4.0-Beta2"

runtime = "2.4.0-Beta2":
  All factories are compatible [OK]
  max(2.3.0, 2.3.20, 2.3.21, 2.4.0-Beta2) = 2.4.0-Beta2 -> selects compat-k240_beta2

runtime = "2.4.0" (stable):
  All factories are compatible (2.4.0-Beta2 < 2.4.0) [OK]
  max = 2.4.0-Beta2 (if no stable-specific factory is registered yet)
  -> Decide whether to add compat-k240 for stable or reuse compat-k240_beta2
```

## Recommended Property-Based Tests

Verify behavior broadly with Kotest property tests:

```kotlin
class KotlinToolingVersionTest : FunSpec({
    test("STABLE always greater than any classifier on same major.minor.patch") {
        checkAll<Int, Int, Int>(iterations = 5000) { major, minor, patch ->
            val ma = (major and 0x7fff)
            val mi = (minor and 0x7fff)
            val pa = (patch and 0x7fff)
            val stable = KotlinToolingVersion("$ma.$mi.$pa")
            listOf("Beta1", "Beta2", "RC1", "RC2", "Alpha1", "dev-123").forEach { c ->
                stable shouldBeGreaterThan KotlinToolingVersion("$ma.$mi.$pa-$c")
            }
        }
    }

    test("compareTo is consistent with equals") {
        checkAll<String>(iterations = 5000) { /* random valid version strings */ ... }
    }
})
```
