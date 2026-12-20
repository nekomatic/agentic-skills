# Troubleshooting

| Symptom | Cause | Fix |
|---|---|---|
| `Make sure the Kotlin version 2.2.0 or newer is applied.... was not able to access Kotlin plugin classes` | Vanniktech and KGP are in different classloaders | Add KGP's plugin marker to the dependencies of the convention build (`buildSrc` / `build-logic`) (`references/convention-options.md` section 1) |
| `The request for this plugin could not be satisfied because the plugin is already on the classpath with an unknown version` | A plugin already on the `buildSrc` classpath was requested with a version (`alias(...)` / `version "x"`) | Replace with `id(libs.plugins.<alias>.get.pluginId)`. Root `alias(...) apply false` lines may be deleted |
| `Plugin [id: 'org.jetbrains.kotlin...'] was not found... (plugin dependency must include a version number for this source)` | In an included build (`build-logic`) layout, KGP was requested by `id` only | Keep `alias(...)` (with version) when using `build-logic` |
| `Unresolved reference: SonatypeHost` | `SonatypeHost` was removed in Vanniktech 0.34.0 | Change `publishToMavenCentral(SonatypeHost.CENTRAL_PORTAL)` to `publishToMavenCentral` |
| `The value for extension 'mavenPublishing' property '...' is final and cannot be changed` | `publishToMavenCentral` / `signAllPublications` was called twice (e.g., both `mavenCentralPublishing=true` in `gradle.properties` and in the DSL), or a module called `coordinates(...)` again | Use only one place. Do not call `coordinates` in modules; override only `pom` |
| `no configured signatory` / `Cannot perform signing task... because it has no configured signatory` on `publishToMavenLocal` | Signing is enabled without a key present | Check the signing condition in the convention plugin (`references/convention-options.md` section 2). Match the last segment of qualified task names |
| `401 Unauthorized` on publish | `MAVEN_CENTRAL_USERNAME` / `MAVEN_CENTRAL_PASSWORD` do not match the Central Portal User Token (must use a Token, not account login credentials) | Regenerate the User Token in Central Portal and update the Secrets |
| `BAD_PASSPHRASE` / `Could not read PGP secret key` during signing | `SIGNING_PASSWORD` does not match the key passphrase, or `GPG_KEY_CONTENTS` is not the full ASCII armor (BEGIN~END lines) | Re-register with `scripts/setup-secrets.sh --key-id <key>` |
| `Invalid signature` / `Could not find a public key` during Central validation | The public key has not propagated to the keyserver | Run `gpg --keyserver.ubuntu.com --send-keys <FINGERPRINT>` (propagation takes several minutes+) |
| `Javadocs must be provided` / `Sources must be provided` during Central validation | Missing javadoc or sources jar | Check that Vanniktech's default (`configureBasedOnAppliedPlugins`) is not overridden. For Dokka, pass `dokkaGeneratePublicationJavadoc` (`dokkaGenerate` produces an empty jar) |
| `Unresolved reference` on all symbols for older Kotlin consumers | Published metadata is too new | Lower `languageVersion` / `apiVersion` / `coreLibrariesVersion` (`references/convention-options.md` section 6) |
| `xcrun... non-zero exit code: 72` on iOS targets | Only Command Line Tools installed; full Xcode is missing | Install Xcode and run `sudo xcode-select -s /Applications/Xcode.app/Contents/Developer`. Use a macOS runner in CI |
| `publish.yml` does not trigger for pre-releases | Using `types: [released]` or `[prereleased]` | Change to `types: [published]` |
| `Could not resolve all files for configuration ':classpath'` (CI) | `setup-gradle` cache inconsistency | Re-run all jobs |
