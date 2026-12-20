# C# Code Slopwatch Audit Rubric (`SWC-01`--`SWC-08`)

Detailed Pass 1 scan criteria and Pass 2 verification rules for this critic.

## `SWC-01`: Disabled / Skipped Tests (`BLOCK` default)
- **What to grep**: `Skip\s*=`, `\[Ignore\b`, `Skip\.If` inside `*Test*.cs` or `tests/`.
- **Why it matters**: Agents and stressed engineers often turn red CI green by skipping failing tests rather than fixing regressions.
- **Pass 2 filter**:
 - Keep as `BLOCK` if skip reason is vague (`"flaky"`, `"TODO"`, `"fix later"`, empty) or hides a recently broken behavior.
 - Downgrade to `CONCERNS` if gated by an explicit platform check (`Skip = "Windows only"`) or linked issue ticket with an owner.
- **Fix**: Restore execution, replace non-deterministic clock/network dependency with `FakeTimeProvider`/`Testcontainers`, or delete obsolete tests explicitly.

## `SWC-02`: Broad `#pragma warning disable` (`BLOCK` default)
- **What to grep**: `#pragma warning disable`, `SuppressMessage`.
- **Why it matters**: File-wide or un-restored pragma suppressions hide real nullability, analyzer, AOT trimming, and threading bugs (`IL2026`, `VSTHRD*`, `CS86*`, `CA*`).
- **Pass 2 filter**:
 - Filter out or mark `INFO` only when: (a) scoped tightly to 1--3 lines, (b) paired with matching `#pragma warning restore`, and (c) accompanied by a concrete justification comment.
 - Keep as `BLOCK` for global/un-restored pragmas, wildcard IDs, or newly added suppressions hiding bugs introduced by the PR.

## `SWC-03`: Empty or Swallowing `catch` Blocks (`BLOCK` default)
- **What to grep**: `catch\s*\([^)]*\)\s*\{\s*\}`, `catch\s*\{\s*\}`, `catch` bodies containing only a comment or `return true`/`return null` without logging/context.
- **Why it matters**: Silent exception swallowing corrupts state downstream and makes outages invisible.
- **Pass 2 filter**:
 - Narrow exception filters (`catch (OperationCanceledException) when (ct.IsCancellationRequested)`) on intentional shutdown cancellation are valid -- do not flag.
 - Broad `catch (Exception)` returning default values without telemetry is always `BLOCK`.

## `SWC-04`: Global `NoWarn` / Disabled Analyzers (`BLOCK` default)
- **What to grep**: `<NoWarn>`, `<RunAnalyzers>false`, `<TreatWarningsAsErrors>false`, `<Nullable>disable` in `.csproj` and `Directory.Build.props`.
- **Why it matters**: Project-wide suppression defeats CI quality gates for every future PR.
- **Pass 2 filter**:
 - Pre-existing documented legacy baseline waivers -> `CONCERNS`.
 - Newly added `<NoWarn>` entries (especially `CS86*`, `SYSLIB*`, `IL*`, `RS*`, `CA2*`, `CA5*`) -> `BLOCK`.

## `SWC-05`: Timing Hacks in Tests (`CONCERNS` / `BLOCK`)
- **What to grep**: `Task\.Delay\(`, `Thread\.Sleep\(` inside `*Test*.cs`.
- **Why it matters**: Fixed sleeps slow test suites and introduce CI-only race flakes when runners are busy.
- **Pass 2 filter**:
 - `Thread.Sleep` inside async tests or `Task.Delay` used to "wait for background task to finish" -> `BLOCK`.
 - Short explicit cancellation-timeout tests verifying real timer behavior -> `INFO` / filter.
- **Fix**: Inject `TimeProvider` (`FakeTimeProvider`), synchronize via `TaskCompletionSource` / `SemaphoreSlim` / `Channel<T>`, or use bounded async wait helpers.

## `SWC-06`: Inline `Version=` Bypassing CPM (`CONCERNS` default)
- **Check first**: Does `Directory.Packages.props` exist at repo root with `<ManagePackageVersionsCentrally>true`? If not, skip this rule.
- **What to grep**: `<PackageReference[^>]*Version=` in `.csproj` files.
- **Why it matters**: Inline `Version=` causes version drift, restore failures (`NU1008`), or silent dependency downgrades across projects.
- **Fix**: Remove `Version="..."` from `.csproj` and declare `<PackageVersion Include="..." Version="..." />` in `Directory.Packages.props`.

## `SWC-07`: Assertion-Free or Tautological Tests (`CONCERNS` default)
- **What to look for**: `[Fact]`/`[Test]` methods with zero `Assert.*`/`await Assert.That`/`Should`/`Verify(` calls, or assertions checking `Assert.True(true)` / mocked return values equal to the exact stubbed constant.
- **Fix**: Assert real observable outputs, state transitions, HTTP status codes, or error contracts.

## `SWC-08`: Null-Forgiving (`null!` / `!.`) Abuse (`CONCERNS` default)
- **What to grep**: `null!`, `!\.` in non-generated `.cs` files (excluding EF `DbSet<T> => Set<T>` and test assertions explicitly checking non-null first).
- **Why it matters**: Null-forgiving operators silence compiler flow analysis without proving runtime non-nullity, turning compile-time checks into `NullReferenceException` crashes.
- **Fix**: Prefer `required init`, constructor initialization, `Option<T>`/`Result<T, E>`/`ErrorOr<T>`, `Try*(out var...)`, empty collections `[]`, or explicit `ArgumentNullException.ThrowIfNull`.
