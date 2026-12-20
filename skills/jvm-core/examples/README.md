# Examples

Original integration skeletons showing how core Java 21+, Kotlin, and IntelliJ Swing
patterns from `references/` wire together. These folders are partial source subsets --
not standalone Gradle/Maven projects -- and are never compiled or executed inside this
repository.

| Folder | Pairs with reference |
| --- | --- |
| `virtual_threads_sealed_adt/` | `references/01_core_adts_spring_boot.md` and `references/02_core_concurrency_error_prone_numerics.md` |
| `ktor_arrow_raise/` | `references/03_core_ktor_arrow_kotlin_idioms.md` |
| `intellij_swing_udf/` | `references/05_intellij_swing_architecture.md` |

Package names use `com.example.<feature>` for clarity. Adjust package names, dependency
versions, and target JDK/Kotlin baselines before integrating into a host project.
