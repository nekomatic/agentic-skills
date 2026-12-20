# Kotlin Library Bootup Pipeline

Generate a complete Kotlin / KMP library project and verify that it builds,
passes checks, and publishes locally.

Copying, conditional branching, placeholder substitution, renaming, and
leftover-placeholder detection are handled by `scripts/scaffold.sh`; build
verification is handled by `scripts/verify.sh`. **Your responsibility is only
to gather inputs, run the scripts, review the generated output, and analyze
failures if any occur.**

## Delegation Routing

This skill creates the foundation for a standard library only. Delegate the
following concerns to their dedicated workflows (they may be layered on top
after bootstrapping):

| Goal | Dedicated Workflow |
|---|---|
| KSP processor | KSP plugin setup workflow |
| Compiler plugin / multi-Kotlin-version support | Kotlin compiler plugin setup/dev workflow |
| Cross-module collection | Collector compiler plugin workflow |
| Snapshot testing / property-based testing setup | KMP snapshot testing setup workflow |
| GPG key creation and GitHub Secrets registration | Maven Central publish secret setup script |
| IntelliJ plugin | IntelliJ plugin development workflow |

## Usage

### Inputs to Confirm

Skip confirming any item already clear from the user's request. Confirm from
top to bottom rather than asking everything at once.

1. **Name** (`--name`) -- kebab-case. Becomes the rootProject name, convention
 plugin id prefix, and artifactId prefix.
2. **Package** (`--package`) -- e.g. `io.github.<owner>.<name>`. `groupId`
 defaults to the same value (override with `--group-id`).
3. **Targets** (`--targets`) -- choose one of three presets (see
 `references/targets.md` for tradeoffs):
 - `standard` (default): android / jvm / js / wasmJs / iOS
 - `full`: standard + macOS / watchOS / tvOS / Linux / Windows / androidNative / wasmWasi
 - `jvm`: JVM only (does not generate Android or Apple configuration)
4. **Included components** (all included by default; ask only what to omit):
 - integrationTest (standalone build consuming published Maven coordinates) -- omit with `--skip-integration-test`
 - docs site (Astro Starlight + GitHub Pages) -- omit with `--skip-docs-site`
 - bundled skills (bump-library-version / release-note / verify-changes) -- omit with `--skip-ai-skills`
 - GitHub Actions -- omit with `--skip-ci`
5. **GitHub owner / repo** -- inferred from `origin` if `--dest` is a GitHub
 clone; otherwise ask.
6. Optional: initial module name (`--module-name`, default `<name>-core`), POM
 description and developer metadata (`--description` / `--developer-id` /
 `--developer-name`).

Keep the Kotlin version at the catalog default unless requested otherwise. When
changing it, pass both `--kotlin-version` and a matching `--ksp-version`
**manually** (KSP2 versions independently from Kotlin, and the script does not
auto-align them).

### Step 1: Run scaffold.sh

```sh
bash "${CLAUDE_SKILL_DIR}/scripts/scaffold.sh" --dry-run \
  --dest <dest> --name <name> --package <package> --targets <standard|full|jvm> [options]
```

Inspect the planned layout with `--dry-run`, then re-run the same command
without `--dry-run`.

**Execute the script as-is without reading, rewriting, or reimplementing it.**
`scaffold.sh --help` is the SSoT for flags, substitution rules, and
conditional syntax. If the destination already contains files, the script stops;
confirm with the user before passing `--force`. If leftover-placeholder
detection stops the script, report it as a skill bug rather than patching the
output manually.

### Step 2: Review the Generated Output

Check the printed file list and verify:

- Name, package, groupId, and owner/repo match expectations (README header,
 `gradle/libs.versions.toml`, and POM in
 `build-logic/src/main/kotlin/<name>.publish.gradle.kts`).
- Targets match the chosen preset (`build-logic/src/main/kotlin/Targets.kt`;
 absent for `jvm`).
- No traces remain of skipped components (README Modules table, `CLAUDE.md`,
 `ci.yml` jobs).
- Sample API (`<Pascal>` class) and test are starter templates meant to be
 replaced.

For the rationale behind each structural choice, read `references/techniques.md`.

### Step 3: Run verify.sh

```sh
bash "${CLAUDE_SKILL_DIR}/scripts/verify.sh" --project-dir <dest> --bootstrap-wrapper --fresh
```

**Execute the script as-is without reading, rewriting, or reimplementing it.**
`verify.sh --help` is the SSoT for executed steps and ordering. Logs for each
step are saved in `<dest>/.local/tmp/`. If any step is `FAILED`, read its full
log to diagnose the cause (do not slice carelessly with `grep` / `tail`). Missing
environment prerequisites (Android SDK, Gradle, pnpm, etc.) either stop with
remediation instructions or report `SKIPPED`; relay that message to the user.

### Step 4: Next Steps

Guide the user to:

1. Run `git init` (if not already initialized) and commit the generated files
 together with `*/api/` (BCV dumps).
2. Replace the sample API with the real API and re-run `./gradlew apiDump`.
3. If publishing to Maven Central, register GPG keys and GitHub Secrets using
 the secret setup script from the Maven Central publish workflow.
4. If using the docs site, set GitHub Settings > Pages > Source to
 "GitHub Actions".
5. If KSP, compiler plugins, or snapshot testing are needed, invoke the
 appropriate workflow from the Delegation Routing table above.

## Resources

| Resource | When to read / use |
|---|---|
| `scripts/scaffold.sh` | Run in Step 1 (do not read/modify). SSoT for flags and substitutions |
| `scripts/verify.sh` | Run in Step 3 (do not read/modify). SSoT for verification steps and order |
| `references/techniques.md` | Rationale and sources for each generated pattern; review or customization |
| `references/targets.md` | Target preset tradeoffs and Apple target activation rules |
| `references/compatibility-floor.md` | How the Kotlin compatibility floor works and KMP JS/Wasm constraints |
| `references/extensions.md` | Unimplemented extensions (Compose / kover / Konsist / context7.json) and known limits |
| `example/`, `assets/project/` | Source templates for `scaffold.sh` (do not edit or copy manually) |
