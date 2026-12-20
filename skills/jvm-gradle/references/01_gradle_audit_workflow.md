# Gradle Best Practices Audit Workflow and Detection

## Audit and Apply Workflow

## Gradle Best Practices

Audit a project against the official Gradle best practices, produce a structured findings report, and propose concrete code changes to fix the issues. Checks and fixes cover build scripts (`*.gradle.kts`, `*.gradle`), settings files, `gradle.properties`, the wrapper config, the version catalog, and Java/Kotlin/Groovy source under `buildSrc/` and `build-logic/`.

**The best-practices catalog ships with this skill, pre-digested, under `references/`.** Read it from disk. Do not fetch anything from the network at run time.

### Sources of truth

The catalog is layered so that each run reads only the layer it needs. **Read no more of it than the steps below tell you to** -- every `Read` result stays in context and is re-sent on every later turn, so a file read once costs tokens on every turn after it.

- **`references/detection.md`** -- how to read an entry, plus the symptom index. Read once, in Step 3.
- **`references/<category>.md`** -- one file per category, holding each entry's title, anchor, severity band, precondition, detection recipe, and a one-line fix summary. Terse by design: this is the layer you read to *decide*, and it carries everything needed to write a finding -- including its **Fix:** line. Read only the ones Step 2 selects. Seven files: `general.md`, `structuring-builds.md`, `dependencies.md`, `tasks.md`, `performance.md`, `security.md`, `testing.md`.
- **`references/fixes/<anchor>.md`** -- one file per practice: the rule, the fix in full, and for most entries the documentation's own `Don't`/`Do` pair in Kotlin DSL. Optional depth, never a required layer. Read one **only when the category entry's `Fix:` line is not enough to make the change**, and then one at a time as you reach each fix -- never up front. There are 48; loading them speculatively wastes context for no gain.
- **`references/index.md`** -- provenance only: the capture date, the source URLs, and the full 48-entry listing used to regenerate the catalog. **Never read it at run time.** Everything a run needs from it is already here; it costs ~7,400 characters and a turn for nothing.

The direct link for any best practice is `https://docs.gradle.org/current/userguide/best_practices_<category>.html#<anchor>`. The URL segment is the category file's name with dashes as underscores, so `structuring-builds.md` -> `best_practices_structuring_builds.html`. Cite those URLs so the reader can follow up -- but read the bundled file, never fetch it. A handful of the newest anchors do not resolve on `current` yet; for those, cite `https://docs.gradle.org/nightly/userguide/...` instead.

### Modes

- **Audit mode** (default -- "check my build", "audit gradle", "are there issues?"): run Steps 1-5 and stop after presenting the report. Then offer to apply fixes in Step 6.
- **Apply mode** ("apply best practices", "fix my build", "modernize my build"): run Steps 1-5 to gather findings, briefly summarize them, and proceed directly into Step 6 -- proposing fixes for the highest-priority items first.

### Never block on a question

If no reply can reach you -- an automated or single-turn run that ends before anyone could answer -- treat every "ask the user" or "get confirmation" step in this skill as: choose the recommended option, record the decision and its rationale in the report, and continue. Never end the session waiting for input. For structural fixes, write the plan into the report instead of asking, then execute it.

### Step 1: Discover the project's Gradle files

Find Gradle-related files in the project by glob pattern:

| Pattern | Purpose |
|---------|---------|
| `**/settings.gradle.kts`, `**/settings.gradle` | Settings files |
| `**/build.gradle.kts`, `**/build.gradle` | Build scripts (root + subprojects) |
| `**/gradle.properties` | Properties files (root + subprojects) |
| `**/gradle/wrapper/gradle-wrapper.properties` | Wrapper config |
| `**/gradle/libs.versions.toml` | Version catalog |
| `**/buildSrc/**/*.{kt,kts,groovy,java}` | buildSrc sources (including `src/main/`) |
| `**/build-logic/**/*.{kt,kts,groovy,java}` | build-logic sources (including `src/main/`) |
| `**/*.gradle.kts`, `**/*.gradle` | Convention plugins and other Gradle scripts |

Read each discovered file -- the checks depend on contents, not just existence.

If no Gradle files are found at all, tell the user this doesn't appear to be a Gradle project and stop.

### Step 2: Read only the category files this project can violate

Triage first, from what Step 1 found. Read a category file only if its precondition is met:

| Category file | Read it when |
|---|---|
| `general.md` | Always -- every Gradle build. |
| `performance.md` | Always -- every Gradle build. |
| `dependencies.md` | Any `dependencies {}` block, any `repositories {}` block, or a version catalog exists. |
| `structuring-builds.md` | More than one project, or source files present anywhere, or `buildSrc/` exists, or `include(` appears in settings. |
| `tasks.md` | The build registers or configures a task, or `buildSrc/` / `build-logic/` holds task or plugin source. Skip entirely when none of those exist. |
| `security.md` | A wrapper exists (`gradle/wrapper/gradle-wrapper.properties`), or the build produces archives (`jar`, `war`, any `AbstractArchiveTask`). |
| `testing.md` | The project defines a custom task type or plugin. Skip for a build that only consumes plugins. |

A category you skip is a legitimate *not applicable* -- count its entries and say which categories you skipped and why, rather than silently dropping them.

If a category file is missing or unreadable, say so and stop -- do not fall back to memorized best practices or to fetching the docs.

### Step 3: Take each entry's detection approach from the catalog

**Read `references/detection.md` now.** It holds the anatomy of a catalog entry
(`When:` / `Detect` / severity / `Fix:`), the rule that a recipe's listed tokens
are examples rather than a closed set, the four entries that can only be decided
by comparing files against each other, and the symptom index mapping build-script
tokens to entries. It replaces re-deriving any check yourself.

### Step 4: Check the project

Record each finding with: best practice title, anchor URL, file(s) and line(s) where the violation appears, a one-sentence description, and the severity band. The category entry's `Fix:` line is the report's **Fix:** line -- a run that reports findings without opening a single file under `references/fixes/` is working as intended.

Violations are not mutually exclusive: one line can violate several practices at once, and matching a line to one practice does not exhaust it. Example: `dependsOn 'listMaintainedCars'` between two tasks with actions violates both *Don't hardcode task names* (the string) and *Avoid dependsOn* (the coupling) -- fixing the string form to `dependsOn someTaskProvider` resolves the first and leaves the second. Record one finding per violated practice, even when findings share a line.

### Step 5: Present the report

If no issues were found, emit a single line: **No issues found.** Then stop.

Otherwise:

```
# Gradle Best Practices Audit

Catalog: bundled with this skill -- captured [catalog_captured], Gradle [catalog_gradle_version]
Best practices evaluated: N
Best practices not applicable: N

## Summary
| Priority | Count |
|---|---|
| High | N |
| Medium | N |
| Recommendation | N |

## Issues

### [Category]

**[Best Practice Title]** -- [High / Medium / Recommendation]
- **Where:** file.gradle.kts:12, other-file.gradle.kts:5
- **Issue:** What's wrong, concretely.
- **Fix:** What to change.
- **Reference:** https://docs.gradle.org/current/userguide/best_practices_<category>.html#<anchor>
```

### Optional: HTML report

If the user asks for an HTML report (sortable by priority/location with clickable links), offer to write one to `build/reports/best-practices-audit.html` instead of (or in addition to) the markdown report.

### Step 6: Apply fixes

In Audit mode, ask: "Would you like me to apply any of these fixes? I can propose code changes to your build scripts, settings, properties, version catalog, and source under `buildSrc/` / `build-logic/`." If no reply can come (see "Never block on a question"), apply the fixes without asking.

In Apply mode, skip the question and proceed directly.

When applying fixes:
- In a `references/fixes/` file, the **Don't** block is the shape to match and the **Do** block the shape to write. Long blocks are excerpted around the lines that actually differ, with `//...` marking the elision; copy the shape, not the surrounding scaffolding. Open one when the category entry's `Fix:` line leaves the change ambiguous, or when you want the documentation's exact `Do` shape rather than your own phrasing. If the fix is unambiguous, apply it and move on.

 Five entries (`modularize_builds`, `no_source_in_root`, `favor_composite_builds`, `use_convention_plugins`, `test_custom_types_with_testkit`) carry no `Don't`/`Do` pair, because the documentation's example is a whole-project layout; their `Fix` prose is the specification, so consult those when touching project structure.
- Start with the highest-priority issues. Group related fixes (e.g., all `repositories {}` blocks moved at once).
- For **straightforward fixes** (adding `org.gradle.caching=true`, renaming `-all.zip` to `-bin.zip`, adding `rootProject.name`, swapping `apply plugin:` for the `plugins {}` block, adding `group`/`description` to a task, replacing `.get` with `.map { }`), edit the file in place and show the diff.
- For **source-level fixes** in `buildSrc/` or `build-logic/` (replacing `PathSensitivity.ABSOLUTE`, removing `project.` access inside `@TaskAction`, adding `attributes { }` to consumable configurations), apply the edit and re-read the file to confirm it still compiles.
- For **structural fixes** (migrating `buildSrc/` to `build-logic/`, modularizing a project, converting Groovy DSL to Kotlin DSL, extracting convention plugins from duplication), describe the plan first, get user confirmation -- or, unattended, record the plan and proceed without it -- then apply incrementally with a checkpoint after each step.
- After each fix, confirm the change resolved the issue by re-running that entry's `Detect` line against the changed tree -- not by re-reading your own edit. The two differ more often than they should: a file emptied but not deleted, a provider un-`get`-ed but handed to an API that stringifies it. **A successful build is not confirmation.** Both of those compile and pass `./gradlew build` while leaving the practice violated, so where a fix changes a *value* rather than a declaration, check the value that actually reaches the consumer. If a fix uncovers a related issue (e.g., moving repositories to settings reveals that `FAIL_ON_PROJECT_REPOS` should be set), surface that as a follow-up.
- **Before recording any finding as unfixable, re-read the entry's `Fix:` line to the end.** Several carry more than one route, chosen by a condition -- `avoid_depends_on` branches on whether an artifact flows between the tasks; `avoid_provider_get_outside_task_action` branches on the receiving parameter's type. "This can't be fixed without changing behavior" almost always means the first route was tried, found inapplicable, and the rest of the line went unread. An entry is genuinely unfixable only when every route it names has been tried and the reason each failed is recorded.
- After fixing a line, re-check it against the remaining findings and the full catalog: a fix for one facet often leaves a co-located violation intact, or introduces a new one.
- If the user declines a fix, leave it as-is and move on.

## Detection Guide and Symptom Index

## Detection

### Contents

- [Anatomy of an entry](#anatomy-of-an-entry)
- [Running the checks](#running-the-checks)
- [Symptom index](#symptom-index)

How to read a catalog entry, and which token sends you to which entry. Read
this once, at the start of Step 3.

### Anatomy of an entry

The translation from documentation prose into a concrete check is already done,
once, and recorded in the category files. **Do not re-derive it.** The recipes
are this skill's fixed contract: two runs against the same project must check
the same things the same way, and a re-derived check breaks that.

Each entry is a heading carrying `Title * anchor * Severity`, then:

1. **`When:`** -- the precondition. If the project does not meet it, the entry is
 *not applicable*; count it and move on. (No Kotlin plugin applied means the
 Kotlin-stdlib entry is out. No custom tasks or plugins means the TestKit
 entry is out.)
2. **`Detect (det)` / `Detect (heur)`** -- the check to run against the files
 discovered in Step 1.
 - **`det`, deterministic** -- a specific string, glob, or property value
 answers it yes/no: `distributionUrl` ends in `-all.zip`, `afterEvaluate {`
 anywhere, `PathSensitivity.ABSOLUTE` in custom task source.
 - **`heur`, heuristic** -- requires judgment, usually across several files.
 Flag only on the evidence the entry names, and note the uncertainty in the
 finding.
3. **Severity band** -- the third field on the heading line. High = security
 risks, likely build failures, broken configuration cache, significant
 correctness problems. Medium = suboptimal builds, maintenance burden,
 violations of Gradle conventions. Recommendation = modern idioms and
 nice-to-haves. These bands are this skill's editorial classification; the
 official docs assign none, so do not present them as Gradle ranking one
 practice above another.
4. **`Fix:`** -- the change to make, and what the report's **Fix:** line quotes.

**A recipe's examples are examples, not the whole rule.** Where an entry lists
tokens -- vague catalog keys, duplicated block shapes, eager collection calls --
the list names the shapes seen most often and the entry's sentence is what you
check against. Judge every candidate of that kind against the rule; never clear
a project because its instance was not one of the spellings written down.

**Where an entry names the fix's shape, the shape is load-bearing.** A
construct that resembles it is not it: `if (plugins.hasPlugin("x"))` reads like
`pluginManager.withPlugin("x")` and is the opposite -- an eager test that
silently skips. Read past "is it guarded?" to "is it guarded by *that*?"

### Running the checks

Run every applicable check. Batch the searching by pattern rather than by entry
-- one pass per pattern across the discovered files is cheaper than re-reading
every file once per entry.

### Entries decided by comparing files

Most checks are answered by one file. Four are not, and they are the ones a
file-by-file sweep walks straight past, because no single file is wrong -- the
violation lives in a *relationship*:

| entry | the comparison |
|:--|:--|
| `use_convention_plugins` | the same configuration in two or more build scripts |
| `avoid_duplicate_dependencies` | a coordinate declared directly *and* reaching the project through an `api(project(":other"))` |
| `avoid_empty_projects` | a build script at `a/b/` with none at `a/` |
| `use_unique_output_files_and_directories` | two tasks, possibly in different projects, writing one path |

The batching above already does most of this work -- you just have to read it
that way. **For every pattern you grep, look at how many distinct build scripts
it hit.** One hit is a candidate for whichever entry sent you looking; two or
more hits of the same block is *additionally* evidence for
`use_convention_plugins`, whatever you were originally searching for. When a
build script declares `project(":other")`, open `other/`'s script before moving
on -- that pair is the only place `avoid_duplicate_dependencies` is visible.

Run this pass before writing the report, not after. Restructuring the build
during Step 6 can dissolve the duplication that was the evidence, and an entry
you never recorded cannot be re-derived from the fixed tree.

### Symptom index

The patterns to batch on. Each row is a literal you can `grep` for and the entry
it belongs to; the entry in the category file is still the contract -- this table
only tells you which entry to go and read, and never what to report.

It exists because a token in a build script is the thing you actually see first.
Scanning `lib/build.gradle.kts` and meeting `outputs.cacheIf { true }` is no use
if nothing connects that string to `use_cacheability_annotations` until you have
already opened `tasks.md` for another reason.

Presence is only one of three ways a row fires. Several fire on a token that is
**missing**. A few fire on where a file **sits** rather than on anything written
inside it -- and a file you have already opened and filed findings against is not
finished with, because its own directory may be the symptom.

| grep for | entry | category |
|:--|:--|:--|
| `afterEvaluate` | `avoid_after_evaluate` | general |
| `apply plugin:`, `apply(plugin =`, `buildscript {`, `classpath` | `use_the_plugins_block` | general |
| `extensions.getByType(`, `extensions.getByName(` after an `apply` | `dont_assume_plugin_order` | general |
| `plugins.hasPlugin(`, `pluginManager.hasPlugin(`, `plugins.findPlugin(` -- an eager test posing as a guard | `dont_assume_plugin_order` | general |
| `.internal.`, `org.gradle....Internal` | `do_not_use_internal_apis` | general |
| `@Incubating`, `@OptIn` | `consider_use_of_incubating_apis_carefully` | general |
| `project.logger`, `getProject.getLogger` | `obtain_loggers_via_logging_get_logger` | general |
| a `*.gradle` file where `*.gradle.kts` is meant | `use_kotlin_dsl` | general |
| **no** `rootProject.name` in settings | `name_your_root_project` | general |
| `gradle.properties` inside a subproject directory | `do_not_use_gradle_properties_in_subprojects` | general |
| `-D` / `-P` flags where `gradle.properties` belongs | `use_the_gradle_properties_file` | general |
| `include(` whose path carries a colon after the leading one -- `include(":services:exporter")` already synthesizes `:services` | `avoid_empty_projects` | structuring-builds |
| a build script at `a/b/build.gradle{,.kts}` with **no** build script in `a/` | `avoid_empty_projects` | structuring-builds |
| `src/main/`, `src/test/` in the **root** project | `no_source_in_root` | structuring-builds |
| `buildSrc/` | `favor_composite_builds` | structuring-builds |
| any block repeated across two build scripts -- `java { }`, `tasks.withType<...>`, `plugins { }`, `group =` / `version =`, `repositories { }`, an identical dependency line | `use_convention_plugins` | structuring-builds |
| `repositories {` in a build script rather than settings | `set_up_repositories_in_settings` | dependencies |
| a hardcoded `group:artifact:version`, `val fooVersion =`, `ext`/`extra` | `use_version_catalogs` | dependencies |
| a catalog key that does not name its library -- generic (`core`, `utils`, `stuff`), abbreviated (`gv`), or coined (`theJson`) | `name_version_catalog_entries` | dependencies |
| the same GAV under two configurations, **or** declared directly while also arriving via `api(project(":other"))` | `avoid_duplicate_dependencies` | dependencies |
| `exclude` on `configurations {` / `configurations.configureEach {` | `apply_exclusions_narrowly` | dependencies |
| a consumable/resolvable configuration with **no** `attributes {` | `use_attributes_on_configurations` | dependencies |
| a dependency in map form -- `group:` / `name:` / `version:` (Groovy) or `group =` / `name =` / `version =` (Kotlin) | `single-gav-string` | dependencies |
| `kotlin("stdlib")`, `org.jetbrains.kotlin:kotlin-stdlib` | `dont_depend_on_kotlin_stdlib` | dependencies |
| **no** `content {` / `exclusiveContent {` on a narrow repository | `use_content_filtering` | dependencies |
| `outputs.cacheIf`, `outputs.doNotCacheIf` | `use_cacheability_annotations` | tasks |
| `dependsOn` between two tasks that have actions | `avoid_depends_on` | tasks |
| `.files`, `.asPath`, `.size`, `.isEmpty`, `.toList` on a `FileCollection` -- including `fileTree(...).files` | `avoid_eager_file_collection_apis` | tasks |
| `.resolve`, `configurations.<name>.files`, `.asFileTree`, `.singleFile` | `dont_resolve_configurations_before_task_execution` | tasks |
| `.get`, `.getOrElse(`, `.getOrNull`, `.isPresent` outside `@TaskAction` / `doLast` | `avoid_provider_get_outside_task_action` | tasks |
| a provider passed to an `Object`/`String` parameter -- `systemProperty(k, p)`, `args(p)`, `"$p"` | `avoid_provider_get_outside_task_action` | tasks |
| `project.` *inside* `@TaskAction` / `doLast {` / `doFirst {` | `dont_access_project_instance_inside_task` | tasks |
| `PathSensitivity.ABSOLUTE` | `default_path_sensitivities` | tasks |
| `tasks.register(` / `tasks.create(` with **no** `group` and **no** `description` | `group_describe_tasks` | tasks |
| two tasks writing the same `outputs.dir` / `@OutputDirectory` | `use_unique_output_files_and_directories` | tasks |
| `tasks.getByName("...")`, `tasks.named("...")` with a literal name | `dont_hardcode_task_names` | tasks |
| `map {` whose lambda returns a `Provider` | `map_versus_flatmap` | tasks |
| `Property<List<...>>`, `Property<Set<...>>`, `Property<Map<...>>` | `favor_collection_properties` | tasks |
| `org.gradle.jvmargs` without `-Dfile.encoding=UTF-8` | `use_utf8_encoding` | performance |
| **no** `org.gradle.caching=true` | `use_build_cache` | performance |
| **no** `org.gradle.configuration-cache=true` | `use_configuration_cache` | performance |
| `File(...).readText`, `readLines` at configuration time | `avoid_computations_in_configuration_phase` | performance |
| `distributionUrl` ending `-all.zip` | `prefer_bin_distribution` | performance |
| `distributionUrl` naming a release older than the current one | `use_latest_minor_versions` | general |
| **no** `distributionSha256Sum` in `gradle-wrapper.properties` | `validate_gradle_checksum` | security |
| a committed `gradle/wrapper/gradle-wrapper.jar` -- presence is all that is checkable; genuineness is not decidable offline | `validate_wrapper_checksum` | security |
| `exec(`, `ProcessBuilder`, `Runtime.getRuntime.exec`, or a `distributionUrl` on a host other than `services.gradle.org` | `run_gradle_on_external_projects` | security |
| `: DefaultTask`, `extends DefaultTask`, `: Plugin<Project>` with **no** `GradleRunner` anywhere under `src/` | `test_custom_types_with_testkit` | testing |

A row is a pointer, not a verdict. Read the entry before you report: several
rows carry a `When:` precondition that rules the entry out, two rows fire on the
same token for different practices, and one practice can carry two rows
reachable from opposite directions -- so that missing one still leaves the other.

**The index is not the catalog.** Three of the 48 entries have no row, and for
three different reasons: `modularize_builds` is judged across the whole tree
rather than at any one token; `builds_should_be_reproducible` turns partly on a
block being *absent*; and `build-published-artifacts-securely` is advisory and
is not evaluated at all -- it is reported as standing advice whenever the build
publishes. A clean pass over this table is not a clean audit, and
Step 2's category reading is still what decides which entries apply.

Two anchors are hyphenated (`single-gav-string`,
`build-published-artifacts-securely`) where the other 46 use underscores. That is
upstream's own spelling, taken from the category pages, and it is preserved here
because the anchor *is* the documentation URL fragment.
