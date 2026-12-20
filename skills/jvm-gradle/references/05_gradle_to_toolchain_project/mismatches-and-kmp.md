# Gradle-to-Kotlin Toolchain Mismatches & KMP Details

## Contents

- [No interpolation in module.yaml](#no-interpolation-in-moduleyaml)
- [Module name comes from the directory name](#module-name-comes-from-the-directory-name)
- [Plugin settings without enabled: true are ignored](#plugin-settings-without-enabled-true-are-ignored)
- [Vendored linter plugins vs Gradle defaults](#vendored-linter-plugins-vs-gradle-defaults)
- [No version-catalog bundles](#no-version-catalog-bundles)
- [No buildSrc or convention plugins](#no-buildsrc-or-convention-plugins)
- [Dependency exclusions, plugin isolation, env overrides, and command output](#dependency-exclusions-plugin-isolation-env-overrides-and-command-output)
- [iOS Info.plist and KMP source-set dependencies](#ios-infoplist-and-kmp-source-set-dependencies)

## No interpolation in `module.yaml`

`configFile: ${module.rootDir}/detekt.yml` is taken literally. Use a module-relative path
(`configFile: detekt.yml`). Interpolation works only in `plugin.yaml`.

## Module name comes from the directory name

There is no `name:` field. `actions/checkout` clones into a directory named after the GitHub repo, while a
local worktree may resolve `${module.name}` to something else. Never hardcode the module name into a plugin
task's output path -- use `${module.name}`.

## Plugin settings without `enabled: true` are ignored

```yaml
plugins:
  release: enabled         # shorthand -- only valid with no other settings
  jib:                     # long form -- required as soon as any setting is present
    enabled: true
    container:
      mainClass: com.example.App
```

Settings without `enabled: true` produce only a warning ("Plugin X is not enabled, but has some explicit
configuration") and the plugin is skipped.

## Vendored linter plugins vs Gradle defaults

Diff the flags the vendored plugin passes against the Gradle plugin's default task, and gate anything
stricter behind an opt-in setting so the default matches the old behaviour.

For example, the upstream detekt plugin (`amper/build-sources/detekt/`) passes `--classpath` to `detekt-cli`
by default, enabling type resolution that Gradle's default `detekt` task skips (`UnreachableCode` on
elvis-with-return). Gate it behind `useTypeResolution: Boolean get = false` in `Settings` (see
[references/examples.md](examples.md)).

## No version-catalog bundles

Only `[libraries]` keys resolve (`$libs.<key>`). `$libs.bundles.<name>` does not exist and `[bundles]` in the
catalog is dead config the Toolchain never reads. Replace each bundle with a **module template**:

```yaml
# ktor-server.module-template.yaml -- at the project root; templates cannot declare product:
dependencies:
  - $libs.ktor.server.core
  - $libs.ktor.server.netty
  - $libs.ktor.server.content.negotiation

settings:
  kotlin:
    serialization: json

test-dependencies:
  - $libs.ktor.server.test.host
```

```yaml
# module.yaml
product: jvm/app

apply:
  - //ktor-server.module-template.yaml
```

- Path notation is `//<name>.module-template.yaml`, relative to the project root (where `project.yaml` is).
- No `product:` in a template. Templates may `apply:` other templates; each applies once even via diamond paths.
- Merge semantics: lists append, scalars override, and `module.yaml` wins regardless of `apply:` position.
- Two sibling templates setting the same scalar triggers `"Conflicting values for property"`. Set it in `module.yaml` or a third template.
- Do not convert single-consumer bundles; inline `$libs.*` instead.
- Templates accept platform-qualified sections (`dependencies@jvm`, `settings@android`).

## No `buildSrc` or convention plugins

`buildSrc/`, `build-logic/`, and `includeBuild(...)` have no counterpart, and `project.yaml` carries only
`modules:` and `plugins:`. Translate precompiled convention scripts to `<name>.module-template.yaml`, and
move imperative leftover tasks into local `jvm/amper-plugin` modules:

| Convention script construct | Template counterpart |
|---|---|
| `plugins { kotlin("jvm"), kotlin("plugin.serialization"), id("org.springframework.boot") }` | native `settings:` (`settings.kotlin.*`, `settings.springBoot`,...) |
| `kotlin { jvmToolchain(21) }`, `java { targetCompatibility }` | `settings.jvm.jdk.version`, `settings.jvm.release` |
| `dependencies { implementation / api / testImplementation }` | `dependencies:` (`: exported` for `api`) and `test-dependencies:` |
| `repositories { }` | `repositories:` |
| `tasks.withType<Test> { useJUnitPlatform }` | built-in / `settings.junit` |
| convention script applying another script | nested templates (`apply:` inside template) |
| `allprojects {}` / `subprojects {}` | one shared template applied by every `module.yaml` |
| `tasks.register(...)`, `doLast { }`, imperative tasks | local `jvm/amper-plugin` module |

- Delete `buildSrc/` outright and replace catalog accessors with `$libs.*` directly.
- Keep `plugins:` blocks in each `module.yaml` until verified with `./kotlin show modules` and a real task run.

## Dependency exclusions, plugin isolation, env overrides, and command output

- **No dependency exclusions**: Transitive `exclude(group, module)` has no equivalent; note any extra classpath size in the PR.
- **No plugin-to-plugin dependencies**: Put co-dependent task actions in the same plugin module or extract a shared library.
- **No `-P` / `-D` CLI overrides**: Read ephemeral overrides (force-version, skip-checks, image tags) from environment variables inside `@TaskAction` (`<PLUGINID>_<UPPERCASE>`).
- **Capturing command output**: `println` from `@TaskAction` is log-prefixed (`INFO:<module>:<task>@<plugin> <value>`). Have the task write to an env-configured file path or read git state (`git describe --tags --exact-match HEAD`).
- **Test resources shadow `generated.resources`**: Inject stub services rather than relying on classpath order.
- **Dependabot stub**: Keep an empty `build.gradle.kts` at root if using Dependabot's `gradle` ecosystem fetcher.
- **amd64-only images on Apple Silicon**: Legacy images like `mongo:3.2` fail under Rosetta/QEMU on ARM Macs; flag as pre-existing if already failing under `./gradlew check`.

## iOS `Info.plist` and KMP source-set dependencies

- **iOS `Info.plist`**: Kotlin Toolchain uses the plist verbatim without Xcode `GENERATE_INFOPLIST_FILE = YES`. Ensure migrated plists include `CFBundleDevelopmentRegion`, `CFBundleExecutable`, `CFBundleIdentifier`, `CFBundleInfoDictionaryVersion`, `CFBundleName`, `CFBundlePackageType`, `CFBundleShortVersionString`, and `CFBundleVersion`.
- **KMP source-set dependencies**: Map `commonMain`, `jvmMain`, `androidMain`, `iosMain`, `commonTest`, `jvmTest` into `dependencies`, `dependencies@<platform>`, `test-dependencies`, and `test-dependencies@<platform>`. Watch for load-bearing natives such as `compose.desktop.currentOs` supplying Skiko natives for JVM Compose UI tests (`dependencies@jvm` or `test-dependencies@jvm`), and verify via `./kotlin show dependencies -m <module>`.
