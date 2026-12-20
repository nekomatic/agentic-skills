# Examples

Curated skeletons showing how the patterns from `references/` wire together across
`TUnit` + `Testcontainers`, `xUnit v3` + `PactNet`, `Playwright` + `WireMock.Net`,
and `MockFileSystem` + `AutoFixture`. Each folder is a **subset of source files** for
one focused capability -- not a runnable solution until packages and containers are
available in an external host project.

All snippets target `.NET 8`, `.NET 9`, or `.NET 10` (`C# 12--14`), use
`FakeTimeProvider` instead of `DateTime.UtcNow`/`Task.Delay`, omit
`null!`/`default!`/`!.`, and pass explicit `CancellationToken`. Assertion packages
use built-in `TUnit` assertions or Apache-2.0 `AwesomeAssertions` (never unapproved
commercial `FluentAssertions` v8+).

| Folder | Pairs with reference |
| --- | --- |
| `tunit_aspire_testcontainers/` | `references/02_tunit_01_tunit_fundamentals_and_assertions.md` and `references/04_testcontainers_03_respawn_and_fixture_reuse.md` |
| `xunit_v3_contract_pact/` | `references/03_xunit_patterns.md` and `references/05_pact_guide.md` |
| `playwright_wiremock_e2e/` | `references/05_playwright_guide.md` and `references/05_wiremock_guide.md` |
| `mockfilesystem_autofixture/` | `references/06_io_abstractions_guide.md` and `references/06_autofixture_guide.md` |

Read each folder alongside its paired reference. Namespaces use `Contoso.Testing.*`
for clarity; adjust to your own namespace and pinned package/image versions.
