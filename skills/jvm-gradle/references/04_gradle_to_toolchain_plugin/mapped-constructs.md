# Mapped Gradle-to-Toolchain Constructs

## Contents

- [Settings -- the extension analog](#settings----the-extension-analog)
- [TaskAction -- the Task analog](#taskaction----the-task-analog)
- [plugin.yaml -- task and command registry](#pluginyaml----task-and-command-registry)

## `Settings` -- the extension analog

Gradle's `myPlugin {... }` extension becomes a `@Configurable` interface. Defaults live in property
getters; nested DSL blocks become nested `@Configurable` interfaces.

```kotlin
package com.example.release

import org.jetbrains.amper.plugins.Configurable

@Configurable
interface Settings {
    val repoDir: String get() = ""
    val tagPrefix: String get() = "v"
    val versionSeparator: String get() = ""
    val initialVersion: String get() = "0.1.0"
    val ignoreUncommittedChanges: Boolean get() = false
    val releaseBranchPattern: String get() = "main|master"
    val checks: ChecksSettings
}

@Configurable
interface ChecksSettings {
    val uncommittedChanges: Boolean get() = true
    val aheadOfRemote: Boolean get() = true
    val snapshotDependencies: Boolean get() = true
}
```

Consumers set what they need in `module.yaml`, keyed by `pluginInfo.id`; omitted values fall back to the
getter default:

```yaml
plugins:
  release:
    enabled: true
    tagPrefix: "v"
    initialVersion: "0.1.0"
    ignoreUncommittedChanges: false
    checks:
      aheadOfRemote: true
```

## `@TaskAction` -- the Task analog

A Gradle `Task` subclass becomes one top-level `fun` per file under `src/tasks/`. `Path` parameters carry
`@Input` or `@Output`; the settings object is wired separately in `plugin.yaml`.

```kotlin
package com.example.release.tasks

import com.example.release.Settings
import com.example.release.git.GitRepo
import com.example.release.version.VersionPipeline
import org.jetbrains.amper.plugins.Input
import org.jetbrains.amper.plugins.TaskAction
import java.nio.file.Path

@TaskAction
fun currentVersion(
    @Input moduleRootDir: Path,
    settings: Settings,
) {
    val pipeline = VersionPipeline(settings)
    GitRepo.open(moduleRootDir, settings.repoDir).use { repo ->
        println(pipeline.infer(repo).version)
    }
}
```

## `plugin.yaml` -- task and command registry

Each `action:` block wires one `@TaskAction`'s parameters, addressing the function by fully-qualified name in
YAML tag form. `${module.rootDir}`, `${taskOutputDir}`, and `${pluginSettings}` are the documented
references, and `${tasks.<task>.action.<param>}` cross-references another task's parameter.

```yaml
tasks:
  currentVersion:
    action: !com.example.release.tasks.currentVersion
      moduleRootDir: ${module.rootDir}
      settings: ${pluginSettings}

  writeVersion:
    action: !com.example.release.tasks.writeVersion
      moduleRootDir: ${module.rootDir}
      outputDir: ${taskOutputDir}
      settings: ${pluginSettings}

  release:
    action: !com.example.release.tasks.release
      moduleRootDir: ${module.rootDir}
      settings: ${pluginSettings}

generated:
  resources:
    - directory: ${tasks.writeVersion.action.outputDir}

# `writeVersion` stays out of commands: its @Output feeds generated.resources,
# so it already runs whenever something downstream needs the version file.
commands:
  - currentVersion
  - release
```

Every action taking a `Settings` parameter needs its own `settings: ${pluginSettings}` line; omitting it
passes `null`.
