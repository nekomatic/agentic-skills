# kotlin-maven-central-publish-pipeline

Add Maven Central publishing configuration to Kotlin and Kotlin Multiplatform (KMP) projects.

Mechanical setup is handled by two scripts in `scripts/`.
**Execute the scripts directly without reading, rewriting, or reimplementing them.**
Below, `${CLAUDE_SKILL_DIR}` refers to the directory containing this `SKILL.md` (available as an environment variable in Claude Code).

## Prerequisites

- Kotlin project (KMP or JVM)
- Gradle with a version catalog (`gradle/libs.versions.toml` with a Kotlin plugin alias under `[plugins]`)
- Repository hosted on GitHub (uses GitHub Actions)
- `bash` and `git` available (required to run the scripts)

## Step 1: Collect Project Information

Confirm the following details with the user. Skip items that are already clear.

1. **Maven Group ID** -- e.g., `com.example.mylib`
2. **Version location and initial version** -- catalog `[versions]` key (e.g., `mylib = "0.1.0"`) or `VERSION_NAME` in `gradle.properties`
3. **License** -- default: MIT License (the script can infer this from a `LICENSE` file)
4. **GitHub repository URL** (the script can infer this from `git remote get-url origin`)
5. **Developer information** -- ID, name, URL (the script can infer this from the GitHub owner and `git config user.name`)
6. **Modules to publish** -- which submodules should be published to Maven Central
7. **Convention plugin location** -- existing `buildSrc` or an included build (`build-logic`, etc.). Match the existing repository layout

Items 3-5 are inferred automatically by the script, so pass them as flags only when the user specifies them explicitly.

## Step 2: Run setup-publish.sh

```bash "${CLAUDE_SKILL_DIR}/scripts/setup-publish.sh" \
  --description "<project description (in English)>" \
  --group-id <GROUP_ID> \
  --version-ref <catalog key> --version <initial version>   # omit if using VERSION_NAME in gradle.properties
  # When placing under build-logic or similar: --convention-dir build-logic
```

- Only `--description` and the version SSoT (`--version-ref` or `VERSION_NAME` in `gradle.properties`) are required. Other values are auto-inferred; if any cannot be inferred, the script prints what is missing, why, and how to fix it so you can re-run. Use `--help` to list all options.
- What the script does (the script itself is the SSoT):
 1. Idempotently appends the Vanniktech plugin (selecting a compatible version from your Gradle and Kotlin versions) and your library version to the version catalog.
 2. Generates the convention build (`<convention-dir>/build.gradle.kts` and `settings.gradle.kts`), placing KGP / AGP on the same classpath as Vanniktech.
 3. Generates `<convention-dir>/src/main/kotlin/publish-convention.gradle.kts` with placeholders substituted.
 4. Generates `.github/workflows/publish.yml` (release-driven publish) and `publish-check.yml` (`publishToMavenLocal` on PRs). The runner is selected automatically based on whether Apple targets exist.
- Idempotent. Existing files are not overwritten without `--force`.
- The last line of stdout is a JSON result. **The AI handles each item in `action_required`**:
 - Merging into an existing file -> consult the matching file under `example/` and merge manually.
 - "Replace versioned plugin requests" (buildSrc only) -> replace `alias(libs.plugins.X)` on the flagged lines with `id(libs.plugins.X.get.pluginId)` (root `apply false` lines may be deleted).
 - Adding `includeBuild` -> add it inside `pluginManagement { }` in the root `settings.gradle.kts`.

## Step 3: Apply the Convention Plugin to Each Module

**AI responsibility**: Identify the modules to publish and add the following to each module's `build.gradle.kts`:

```kotlin
plugins {
    id("publish-convention")
}

group = "<GROUP_ID>"
version = libs.versions.<versionRef>.get()   // omit both lines if using GROUP / VERSION_NAME in gradle.properties
```

- Override module-specific descriptions with `mavenPublishing { pom { description.set("...") } }`. **Do not call `coordinates(...)`** (the convention plugin derives `artifactId` from `project.path`).
- For optional settings such as Dokka javadocs, `languageVersion` floor for older Kotlin consumers, or signing mode changes, see `references/convention-options.md`.

## Step 4: Verify Locally

```bash
./gradlew publishToMavenLocal
```

Signing is skipped for local publishes, so this succeeds without a GPG key. Verify that artifacts (`pom`, `jar`, `sources`, `javadoc`) are generated for each module under `~/.m2/repository/<group-path>/`.
If this fails, see `references/troubleshooting.md`.

## Step 5: Set Up GPG Key and GitHub Secrets (setup-secrets.sh)

```bash "${CLAUDE_SKILL_DIR}/scripts/setup-secrets.sh"
```

Interactive script that automates: GPG key generation (pass `--key-id` to reuse an existing key) -> extracting `SIGNING_KEY_ID` -> uploading the public key to keyservers -> exporting the ASCII-armored private key -> registering the 5 GitHub Secrets via `gh secret set`.

The only manual step for the user is **issuing a User Token in the Sonatype Central Portal** (the script prints instructions and prompts for input).
Confirmation prompts appear before uploading to keyservers and registering secrets. Use `--dry-run` to preview the execution plan with no side effects.
In environments without `gpg` / `gh` where the script cannot run, see `references/gpg-setup.md` and `references/github-secrets.md` for manual fallback steps.

| Secret Name | Description |
|---|---|
| `MAVEN_CENTRAL_USERNAME` | Sonatype Central Portal User Token username |
| `MAVEN_CENTRAL_PASSWORD` | Sonatype Central Portal User Token password |
| `SIGNING_KEY_ID` | Short GPG key ID (last 8 hex characters of fingerprint) |
| `SIGNING_PASSWORD` | GPG key passphrase |
| `GPG_KEY_CONTENTS` | ASCII-armored GPG private key |

## Step 6: Publish

1. Bump the version SSoT to the release version and merge into `main`.
2. Publish a GitHub Release with tag `v<version>` (pre-release is also supported) -> `publish.yml` verifies tag/version match and non-SNAPSHOT status, then runs `publishAndReleaseToMavenCentral`.
3. For the first release, you may trigger `workflow_dispatch` from the Actions tab (default `dry_run: true`) to run only `check` and `publishToMavenLocal`.

For workflow design rationale and alternatives such as tag-push-driven publishing with automatic Release creation, see `references/release-flow.md`.
