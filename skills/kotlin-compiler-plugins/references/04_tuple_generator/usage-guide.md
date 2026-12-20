# Kotlin Tuple Utility Generation Skill


## Contents

- [Usage](#usage)
- [Generation Method: Run the Bundled Generator](#generation-method-run-the-bundled-generator)

Generates type-safe Tuple utilities for Kotlin/KMP projects by running the bundled parametric generator script (`scripts/generate.py`).

## Usage

Before generating code, confirm the following with the user in **a single message**.

### Confirmation Items

1. **Target module** (for multi-module projects, which module to generate into)
 - Analyze the project structure and suggest a candidate module
 - Ask the user to confirm or specify a different module
2. **Package name and output directory**
 - Infer from the module's existing package structure and suggest a candidate
 - Ask the user to confirm or specify a different package name
3. **Maximum Tuple size** (default: 20, supported range: 4-99)
 - Ask: "Generate Tuple0-TupleN (default: 20)? Enter a different number to change."
4. **File types to generate** (default: all)
 - Let the user select (multiple choice):
 - [+] `Tuple.kt` + `TupleFactory.kt` -- Tuple data classes and tupleOf factories (required, always generated)
 - [+] `TupleToList.kt` -- `toList` extension functions
 - [+] `AbstractTupleSerializer.kt` + `TupleSerializer.kt` -- KSerializer for kotlinx.serialization
 - [+] `AwaitAll.kt` -- Type-safe awaitAll (fail-fast, takes `Deferred`)
 - [+] `AwaitAllCatching.kt` -- `Result`-returning awaitAll: takes `suspend -> T` blocks so one failure does not cancel the rest
 - [+] `TupleResult.kt` -- `allSuccessOrNull` / `allSuccessOrFailure` for a Tuple of `Result`
 - [+] `AllNotNullOrNull.kt` -- allNotNullOrNull utility

### Skipping Confirmation

When the user's intent is clear, skip the confirmation and proceed directly with default settings:
- "with default settings" / "use defaults"
- "generate all" / "include everything"
- Arguments explicitly specify target module, package, and options

### Handling ARGUMENTS

When the skill receives an `ARGUMENTS` parameter:
- Treat `ARGUMENTS` values as **default values** (used to infer the target module, package name, options, etc.)
- When the user message explicitly specifies a value, **prioritize the user message**
- If `ARGUMENTS` conflicts with the user message, follow the user message

### Output Directory Detection

Detect the source set directory based on the module type:

| Module type | Source directory pattern |
|---|---|
| Kotlin Multiplatform (commonMain) | `<module>/src/commonMain/kotlin/` |
| JVM / Android (main) | `<module>/src/main/kotlin/` or `<module>/src/main/java/` |
| Single-module project | `src/main/kotlin/` or `src/main/java/` |

Detection steps:
1. Check `build.gradle.kts` / `build.gradle` for KMP plugin (`kotlin("multiplatform")`) or JVM/Android plugin
2. Look for existing `src/commonMain/kotlin`, `src/main/kotlin`, or `src/main/java` directories
3. Append the package path (e.g., `com.example.tuple` -> `com/example/tuple/`)

### Example Confirmation Message

```
I'll generate Tuple utilities. Let me confirm the following:

1. Target module: **shared** (detected)
   -> Enter a different module name if needed

2. Package: `com.example.tuple` (detected)
   Output: `shared/src/commonMain/kotlin/com/example/tuple/`
   -> Enter a different package name if needed

3. Max Tuple size: **20** (default)
   -> Enter a number to change

4. Files to generate:
   - [+] Tuple.kt + TupleFactory.kt (required)
   - [+] TupleToList.kt (toList() conversion)
   - [+] AbstractTupleSerializer.kt + TupleSerializer.kt (kotlinx.serialization support)
   - [+] AwaitAll.kt (type-safe awaitAll)
   - [+] AwaitAllCatching.kt (Result-returning awaitAll; partial failures stay isolated)
   - [+] TupleResult.kt (allSuccessOrNull / allSuccessOrFailure)
   - [+] AllNotNullOrNull.kt (null-safety utility)
   -> Uncheck any you don't need

OK to proceed?
```

## Generation Method: Run the Bundled Generator

This skill ships a parametric generator at `scripts/generate.py` (Python 3, standard library only) and golden example output under `example/src/commonMain/kotlin/com/example/tuple/`.
**Do NOT generate Tuple code from scratch, and do NOT read, modify, or reimplement the script -- run it as-is.**
It deterministically produces the same code as the example files for any max Tuple size N (4-99), with the package name already applied (no `cp` / `sed` / manual trimming or extending needed).

### Step-by-step

1. Determine the target output directory `<TARGET_DIR>` = source root + package path (e.g., `shared/src/commonMain/kotlin/com/example/tuple`) -- see "Output Directory Detection" above
2. **Run the generator** with the confirmed settings:
   ```bash
   python3 "${CLAUDE_SKILL_DIR}/scripts/generate.py" \
     --package <USER_PACKAGE> \
     --max <N> \
     --out <TARGET_DIR> \
     --parts <PARTS>
   ```
 - `${CLAUDE_SKILL_DIR}` is this skill's directory (the directory containing `SKILL.md`)
 - Pass `--parts` as a comma-separated list matching the selections from confirmation item 4 (when all files are selected, `--parts` may be omitted):

 | Selected files | parts value |
 |---|---|
 | Tuple.kt + TupleFactory.kt (required) | `tuple,factory` -- always generated even if omitted |
 | TupleToList.kt | `tolist` |
 | AbstractTupleSerializer.kt + TupleSerializer.kt | `serializer` |
 | AwaitAll.kt | `awaitall` |
 | AwaitAllCatching.kt | `awaitcatching` |
 | TupleResult.kt | `result` |
 | AllNotNullOrNull.kt | `allnotnull` |
 - The script creates `<TARGET_DIR>`, writes the selected files with the correct package declaration, and prints a single-line JSON result on the last line of stdout
3. **Handle the result** by exit code / JSON `status`:

 | Exit | `status` | What to do |
 |---|---|---|
 | 0 | `generated` | Success. Keep the JSON (`files`, `existing`) for the completion report in Step 6, then continue |
 | 3 | `ACTION_REQUIRED` | Pre-existing Tuple definitions were detected in the module (`existing` in the JSON lists the paths). Ask the user whether to: (a) keep both -- rerun with `--ignore-existing`, (b) use a different package / output directory, or (c) cancel |
 | 2 | -- | Output files already exist in `<TARGET_DIR>`. Confirm overwrite with the user, then rerun with `--force` (keep `--ignore-existing` if it was needed) |
 | 1 | -- | Invalid arguments. Fix the arguments following the `FIX:` line on stderr -- do not edit the script |
 - Detection of pre-existing Tuple definitions (both text search and directory search) is performed automatically by `generate.py`'s preflight. Keep the detected results (the `existing` field in the JSON output) for use in the Step 6 completion message.
4. **Verify and add dependencies** in `build.gradle.kts`:
 Check dependencies and add any missing ones. Notify the user if you add any.
 - If `TupleSerializer.kt` is included:
 - If the `kotlinx-serialization` plugin is not configured -> add it to `build.gradle.kts` (follow official documentation for the correct setup)
 - If the `kotlinx-serialization-json` dependency is not configured -> add it to `commonMain.dependencies` (KMP) or `dependencies` (JVM/Android)
 - If `AwaitAll.kt` or `AwaitAllCatching.kt` is included:
 - If the `kotlinx-coroutines-core` dependency is not configured -> add it in the same way
 - `TupleResult.kt` uses only stdlib `Result`, so no extra dependency is required
5. **Build verification**: Run a compile check to ensure the generated files have no errors:
 - KMP: `./gradlew:<module>:compileKotlinJvm`
 - Android: `./gradlew:<module>:compileDebugKotlin`
 - If errors occur, fix them before completing
6. **Completion message** -- output using the following template:
   ```
   ## Generation Complete

   **Package**: `<package>`
   **Output directory**: `<output_dir>`

   ### Generated Files
   - Tuple.kt
   - TupleFactory.kt
   - ...

   ### Dependencies
   - [No changes / Added: kotlinx-serialization plugin, kotlinx-serialization-json, ...]

   ### Existing Tuple Packages
   - [None / `<package1>`, `<package2>`, ... -- consider removing if no longer needed]

   ### Build Result
   - [SUCCESS / FAILED -- error details]
   ```
 - **Always** report any existing Tuple packages detected by `generate.py` in Step 2 (the JSON `existing` field, covering both text search and directory search results).

### Why This Approach

- The Tuple utilities are ~3,100 lines of fully regular, repetitive Kotlin -- exactly what a deterministic script generates better than an AI: zero context consumption, no trim/extend mistakes, any N from 4 to 99, and no BSD-`sed` portability issues
- `example/` remains the golden reference: `scripts/generate.py --self-test` verifies that the generator reproduces it byte-for-byte (for maintainers; not needed during normal generation)
- The reference `.md` files ([tuple-to-list.md](./tuple-to-list.md), [tuple-serializer.md](./tuple-serializer.md), [await-all.md](./await-all.md), [await-all-catching.md](./await-all-catching.md), [tuple-result.md](./tuple-result.md), [all-not-null-or-null.md](./all-not-null-or-null.md)) document the code patterns for human readers -- they are NOT needed during generation
