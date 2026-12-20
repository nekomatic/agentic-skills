---
paths:
 - "**/src/*Test/**/*.kt"
 - "**/src/test/**/*.kt"
 # @bootup:if integration-test
 - "integrationTest/**/*.kt"
 # @bootup:end
---

# Testing Conventions

## Framework

- Use **kotest** `FreeSpec` (running on JUnit Platform).
- Use kotest matchers (`shouldBe`, `shouldThrow<T>`, etc.) for assertions.
<!-- @bootup:if kmp -->
- Place tests in `commonTest` whenever possible. Put only platform-specific
 behavior in `jvmTest` or other target test source sets.
<!-- @bootup:end -->
<!-- @bootup:if jvm -->
- Place tests in `src/test/kotlin`.
<!-- @bootup:end -->

```kt
class ExampleLibSpec : FreeSpec({
    "returns empty result for empty input" {
        // ...
    }

    "invalid input" - {
        "throws ExampleLibInvalidInputException for negative numbers" {
            shouldThrow<ExampleLibInvalidInputException> { /* ... */ }
        }
    }
})
```

## Test Naming

- **Describe intent (what guarantee is tested).** Prefer the pattern
 "does Y when X".
- Describe behavior and specification rather than implementation steps (avoid
 "calls foo"), so the spec reads like documentation.
- **Do not use sequence numbers.** Avoid `01`, `case1`, `p01`, etc. in test
 names, function names, snapshot names, test package names, or golden file
 names. Numbers shift on edits and carry no meaning.
- Use nesting (`"context" - {... }`) to group preconditions and keep leaf test
 names concise.

## Authoring Rules

- One behavior per test. Do not pack multiple properties into a single test.
- When adding a new test, **temporarily break the implementation once to verify
 the test actually fails**. A green test alone does not prove it checks what
 you think.
- For exception tests, assert not only the exception type but also the
 user-facing message (what happened / how to fix it).
<!-- @bootup:if integration-test -->
- Verify public API usability in `integrationTest/` (standalone build consuming
 Maven coordinates). `@InternalExampleLibApi` opt-in walls and `explicitApi`
 leaks are invisible from inside the core module.
<!-- @bootup:end -->

## Running Tests

```bash
./gradlew jvmTest                    # Fast feedback
./gradlew allTests                   # All targets
# @bootup:if integration-test
./gradlew -p integrationTest test    # Integration tests
# @bootup:end
```

<!-- @bootup:if ai-skills -->
Save logs to `.local/tmp/` before reading them (see `.claude/skills/verify-changes/`).
<!-- @bootup:end -->
<!-- @bootup:if !ai-skills -->
Save logs to `.local/tmp/` before reading them.
<!-- @bootup:end -->
