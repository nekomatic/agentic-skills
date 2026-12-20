# Not Yet Included (Extension Notes)

The following items are intentionally omitted from the v1 scaffold. Add them to
the generated project if needed.

| Item | Status | Notes for Adding |
|---|---|---|
| Compose Multiplatform | Not included | Add a separate convention plugin (`<lib>.kmp.compose`). Compose UI does not support the legacy `js` target, so target `wasmJs` only. Adding a dev module for Hot Reload speeds up iteration (sources: `koma-strict` `koma.strict.kmp.compose`, `compose-preview-lab` `CmpConventionPlugin`). |
| kover (coverage) | Not included | Apply `org.jetbrains.kotlinx.kover` to the root and modules, and add `koverXmlReport` to CI. |
| Konsist (architecture tests) | Not included | Add a JVM test module enforcing package dependencies, naming, and visibility rules. Most useful once the module count grows (source: `ksp-plugin-setup` `ArchTest`). |
| context7.json | Not included | Registration requires a public key, so the scaffold does not generate it. Document registration steps in README. |
| Multi-Kotlin-version compatibility tests | Not included | Verify via a CI matrix that consumers on versions newer than the floor can still build. Reference setup exists in `kotlin-compiler-plugin-setup`. |

## Known Limitations of scaffold.sh

- Changing `--kotlin-version` does not automatically update kotest, AGP, or the
 README's "Kotlin 2.4 or later" note (JS / Wasm / Native floor). Update the
 README floor manually (for KSP handling, see `SKILL.md` Inputs to Confirm).
- Full test suite (watchOS / tvOS simulators) and publishing for the `full`
 preset have not been verified locally.
