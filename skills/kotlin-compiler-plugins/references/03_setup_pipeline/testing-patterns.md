# Testing Patterns for Kotlin Compiler Plugins

## Unit Test with kctfork (KotlinCompilation)

`kctfork` compiles Kotlin sources in memory and lets tests verify the results.

**The full code for the compile helpers (`compile` / `shouldCompileOk` / `loadTopLevelField`) and happy-path tests lives in `example/compiler-plugin/src/test/kotlin/com/example/compilerpluginsetup/ExampleCompilerTest.kt` (SSoT)**, copied and renamed by `scaffold.sh`.

### Helper Design

| Helper | Role |
|---|---|
| `compile(source, dumpIr)` | Compiles in memory with your plugin registered in `compilerPluginRegistrars` |
| `shouldCompileOk` | Asserts `ExitCode.OK`; throws `AssertionError` including `messages` on failure |
| `loadTopLevelField(name, pkg)` | Loads the generated class via the classloader and reads a top-level property by reflection |

Test categories:
1. **Happy path** -- cases where the transformation applies as expected
2. **Error cases** -- cases expected to fail compilation (`ExitCode.COMPILATION_ERROR`)
3. **Edge cases** -- type variations, nesting, multiple parameters, etc.

### Error Case Test

Verify expected compile errors:

```kotlin
test("non-existent function causes compile error") {
    val result = compile("""
        import <your-package>.runtime.<yourFunction>
        val v = <yourFunction><String>("nonExistent", "x")
    """.trimIndent())

    result.exitCode shouldBe KotlinCompilation.ExitCode.COMPILATION_ERROR
    result.messages shouldContain "Function 'nonExistent' not found"
}
```

### Multiple Assertions with `assertSoftly`

Group related assertions so all failures are reported together:

```kotlin
test("multiple parameters") {
    val result = compile("""...""").shouldCompileOk()

    assertSoftly {
        result.loadTopLevelField("v1", pkg = "com.example.test") shouldBe "hello"
        result.loadTopLevelField("v2", pkg = "com.example.test") shouldBe 42
    }
}
```

### Debugging with IR Dumps

To inspect the transformed IR, call `compile(source, dumpIr = true)` (adds `-Xphases-to-dump-after=IrVerification` and dumps the IR to stdout).

## Integration Test

Applies the compiler plugin inside a real Gradle project for end-to-end verification.
**The actual files under `example/` are the single source of truth (SSoT)**:

| Module | Files |
|---|---|
| `test-jvm` (JVM only) | `example/integration-test/test-jvm/build.gradle.kts` + `src/main/kotlin/.../testapp/Main.kt` |
| `test-kmp` (KMP: JVM + JS) | `example/integration-test/test-kmp/build.gradle.kts` + `src/commonMain/kotlin/.../testapp/Main.kt` |

### Design Points

- **`test-jvm`**: `kotlin-jvm` convention + `application` plugin. Applies the compiler plugin directly via `kotlinCompilerPluginClasspath(project(":compiler-plugin"))` and runs with `application { mainClass =... }`
- **`test-kmp`**: `kotlin("multiplatform")` (JVM + JS). `kotlinCompilerPluginClasspath` applies to all targets. Put the runtime dependency and test code in `commonMain` and verify the transformation on each target
- **`Main.kt`**: Asserts runtime values with `check`. A failed `check` exits non-zero, making it detectable in CI

### Running

```bash
# JVM only
./gradlew :integration-test:test-jvm:run

# KMP (JVM target)
./gradlew :integration-test:test-kmp:jvmRun
```

## Gradle Plugin Testing (Two Layers)

Integration tests using `kotlinCompilerPluginClasspath` directly bypass the Gradle plugin. Test the Gradle plugin in two layers:

| Layer | Module | Tool | Coverage | Speed |
|---|---|---|---|---|
| Sanity | `:gradle-plugin:test` | `ProjectBuilder` + `(project as ProjectInternal).evaluate` | DSL registration, `convention` defaults, runtime dependency target (JVM / KMP), version comparison | Seconds |
| E2E | `:integration-test:test-gradle-plugin:test` | Gradle TestKit (`GradleRunner`) + fixture | `plugins { id(...) }` resolution, compiler plugin attachment, runtime dependency, actual compile/run | 30-90s per build |

### TestKit Fixture Structure

Files: `example/integration-test/test-gradle-plugin/` (`build.gradle.kts` / `src/test/kotlin/.../ExampleGradlePluginE2eTest.kt` / `src/test/resources/fixtures/jvm-sample/`)

- The fixture is a **standalone Gradle project not included in the root build**. The test copies it to a temp directory before launching `GradleRunner.withProjectDir(...)` (never pollute `src/test/resources` with `build/` or `.gradle/`)
- Pass this repository's path and Kotlin version via `-Pe2e.rootBuildDir=` and `-Pe2e.kotlinVersion=` (through the test task's `systemProperty`). The fixture's `settings.gradle.kts` reads them with `settings.providers.gradleProperty(...)`
- `pluginManagement { includeBuild(root) }` handles plugin resolution. Regular dependencies (`GROUP:compiler-plugin` from `SubpluginArtifact` and auto-added `GROUP:runtime`) **also require a top-level `includeBuild(root) { dependencySubstitution {... } }`**. For KMP runtimes, substitute both `runtime` and `runtime-jvm`
- This lets you verify unpublished artifacts using the exact consumer syntax without publishing to `mavenLocal` or Maven Central
- Give the fixture `-Xmx1g -XX:MaxMetaspaceSize=768m` in `gradle.properties`. TestKit's child daemon defaults (512 MiB heap / 384 MiB metaspace) can hit `OutOfMemoryError: Metaspace` when loading the Kotlin compiler and plugin, causing flaky failures in random tests
- Pass `--no-configuration-cache` (`includeBuild` + dependency substitution can interact poorly with the configuration cache)
- Print the wiring you want to assert (plugin classpath / runtime classpath) to stdout from a small fixture task and assert on the output
- To test multiple Kotlin versions, override the fixture's Kotlin version with `-Pe2e.kotlinVersion`

When you need a KMP fixture (to verify `kotlin("multiplatform")` + `commonMainImplementation` injection), add `fixtures/kmp-sample/` following the same pattern.
