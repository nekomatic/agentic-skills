---
paths:
 - "**/src/**/*.kt"
---

# Kotlin Code Conventions (Library Core)

## Visibility

Manage library declarations with four tiers. Choose the **narrowest visibility
necessary** for every new declaration.

| Visibility | Meaning |
|---|---|
| `private` | Used only inside the file or enclosing declaration |
| `internal` | Used only within the module |
| `public` + `@InternalExampleLibApi` | Public solely so other modules of this library can call it; not for consumers |
| `public` | Public API intended for consumers |

- `explicitApi` is enabled, so always write `public` explicitly (omitting it
 is a compile error).
- Annotate unstable public APIs with `@ExperimentalExampleLibApi` so consumers
 must opt in.
- The convention plugin already opts library modules into
 `@InternalExampleLibApi` / `@ExperimentalExampleLibApi`. Do not add `@OptIn`
 to this library's own source code.
- After changing the public API, run `./gradlew apiDump` and commit the
 `api/*.api` (`*.klib.api` for klibs) diff. Review every changed line to
 confirm the public surface change is intentional.
- **Evaluate reachability, not just modifiers.** A `public` member inside an
 `internal class` is not reachable from outside.

## Public API Design

- Breaking changes cannot be undone once published to Maven Central. When in
 doubt, keep declarations `internal` or `@ExperimentalExampleLibApi`.
- When exposing a `data class`, remember that `copy` and `componentN` are part
 of the public API (adding properties later is a breaking change).
- Adding subtypes or entries to `sealed` types or `enum` classes can break
 consumer `when` expressions. Plan future extensibility before publishing.
- Adding default arguments can break binary compatibility. Verify with
 `apiCheck` diffs.

## Comments

Write comments in English.

### Public Declarations (`public`, including `@InternalExampleLibApi`)

Always write KDoc in this format:

`````kt
/**
 * <One-line summary. Up to 150 characters.>
 *
 * <More details. Optional.>
 *
 * ## Example
 *
 * ```kt
 * // A minimal, compilable usage example.
 * ```
 *
 * @param <optional>
 * @return <optional>
 * @throws <optional>
 * @see <optional, but strongly recommended when a related declaration exists>
 */
`````

- Include at least one `## Example` section on public declarations (exception:
 `override` declarations, which inherit docs from the overridden member).
- Dokka renders KDoc into `/api-docs/`. Write for library consumers.

### Non-Public Declarations

- Add comments on `private` / `internal` declarations only where real context
 is needed. Do not over-comment.
- Inline comments should explain **why**, not what the code is doing.

## Exceptions

- Throw dedicated exception classes named `ExampleLib<WhatHappened>Exception`.
 Generic exceptions (`IllegalStateException`, etc.) leave consumers unable to
 tell whether the bug is in their code or the library.
- Do not rely on `check` / `require` / `error` / `checkNotNull` /
 `requireNotNull`. Define dedicated exception classes instead.
- Do not accept a `message` parameter in the constructor. Accept structured
 properties and format the message inside the exception class (lets callers
 inspect properties on `catch` and keeps wording in one place).
- Write exception messages in English and ASCII only, ordered as:
 "what happened -> why it is invalid -> how to fix it".
- When the library's own invariant is broken (a bug), state clearly that it is
 an example-lib bug and link `https://github.com/<owner>/<repo>/issues`.
- Group base exception classes by the action the consumer should take (fix
 input / fix environment / report as a bug). Question whether a new base class
 is truly needed before adding one.
- Exception classes are public API, so include KDoc and `## Example`.

## Other

- Do not use unsafe `as`. Use `as?... ?: throw <DedicatedException>` (bare
 `ClassCastException` hides the cause).
- Do not use `!!`. If a value cannot be null, encode that in the type.
- Put everything that can live in `commonMain` into `commonMain`. Use
 `expect` / `actual` only when platform-specific APIs are required.
