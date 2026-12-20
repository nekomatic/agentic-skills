# Live IDE Driver Smoke Tests & UI Tree Inspection

Interactive behavior and timing cannot be verified headlessly. Place a thin **Driver smoke** layer at periodic checkpoints (not every iteration) to confirm plugin load, tool window opening, and basic click wiring.

> **Note**: This Driver layer is a recommended recipe and is **not** wired into `example/build.gradle.kts` by default (`integrationTest` / `testIdeUi` do not appear in `./gradlew tasks` until added). When you wire it, verify at least one smoke test executes and passes.

## Two-Layer Gradle Setup (Thick Functional Tests + Thin Driver)

Separate functional tests (`JUnit 4` for `BasePlatformTestCase`) from Driver tests (`JUnit 5` for `TestFrameworkType.Starter`):

```kotlin
dependencies {
    intellijPlatform { testFramework(TestFrameworkType.Platform) } // BasePlatformTestCase uses JUnit 4
    testImplementation("junit:junit:4.13.2")
}
tasks.test { systemProperty("idea.kotlin.plugin.use.k2", "true") } // Do NOT add useJUnitPlatform() to test

sourceSets {
    create("integrationTest") {
        compileClasspath += sourceSets.main.get().output
        runtimeClasspath += sourceSets.main.get().output
    }
}
configurations.getByName("integrationTestImplementation") {
    extendsFrom(configurations.testImplementation.get())
}
dependencies {
    intellijPlatform { testFramework(TestFrameworkType.Starter, configurationName = "integrationTestImplementation") }
    integrationTestImplementation("org.junit.jupiter:junit-jupiter:5.11.4")
    integrationTestImplementation("org.kodein.di:kodein-di-jvm:7.20.2")
    integrationTestImplementation("org.jetbrains.kotlinx:kotlinx-coroutines-core-jvm:1.10.1")
}
val integrationTest by intellijPlatformTesting.testIdeUi.registering {
    task {
        // Explicit wiring required: registering alone does not attach integrationTest classes/classpath
        val ss = sourceSets.getByName("integrationTest")
        testClassesDirs = ss.output.classesDirs
        classpath = ss.runtimeClasspath
        useJUnitPlatform()
    }
}
```

Run after wiring: `./gradlew test` (headless functional axis) and `xvfb-run./gradlew integrationTest` (headful Linux CI Driver).

## Driver Smoke Scope

- Use the `ui` DSL (`ideFrame { }`, `x(...)` / `xx(...)`, `xQuery { byAccessibleName / byVisibleText / byType("fqcn") / byClass / byAttribute }`, `.click`, `keyboard { }`, `.should("...") { isVisible }`).
- **A Compose UI appears as a single `ComposePanel` in Swing/Driver XPath**; individual Jewel elements or canvas nodes are invisible to Driver. Cover load/open/panel-presence in Driver, and cover element/node correctness via functional tests + `renderComposeScene` snapshots.
- Avoid legacy Remote Robot.

## Inspecting the Live IDE UI Tree for Locators

1. **Driver HTTP endpoint**: Launch with `-Dexpose.ui.hierarchy.url=true` (active only under Driver/Starter, not plain `runIde`) and inspect `http://localhost:<port>/api/remote-driver/` (default `63342`/`63343`) for live Swing XML.
2. **Custom debug `AnAction` (`internal="true"`)**: Walk `java.awt.Window.getWindows` during `runIde` and dump `class`, `accessiblename`, `visibletext`, and `bounds` in XML format matching Driver XPath attributes.
3. **Canvas hit-box dump `AnAction`**: Dump graph IR + computed node hit-boxes to debug canvas layouts and share hit-test coordinates with functional tests.

## Integration Loop & Android Studio

- Use `./gradlew runIde` with dynamic-plugin auto-reload for live integration checks.
- Run functional tests (`model`/`AA`/`PSI`) against IDEA SDK (`IU 261`); reserve AS-specific checks (build-number skew, bundled AS plugin interactions) for periodic Driver or manual `runIde` targeting AS (`gotchas.md`).
- **Standalone plugin build CI gate**: If the plugin module is an independent Gradle build, root `check`/`test` will not run it automatically; add an explicit CI gate calling the plugin build.
