# 16. Expand-and-Contract Migration & Delivery Pipeline (.NET 8--10)

## Contents

- [Phase Flow & Human Stop-Gates](#phase-flow--human-stop-gates)
- [Retry Caps & Rollback Protocol](#retry-caps--rollback-protocol)
- [Phase 1: Discover](#phase-1-discover)
- [Phase 2: Plan](#phase-2-plan)
- [Phase 3: Implement](#phase-3-implement)
- [Phase 4: Verify](#phase-4-verify)
- [Phase 5: Hardening](#phase-5-hardening)
- [Phase 6: Sign-Off & Rollback Verification](#phase-6-sign-off--rollback-verification)
- [Sign-Off Template](#sign-off-template)

## Phase Flow & Human Stop-Gates

`1. Discover -> 2. Plan -> 3. Implement -> 4. Verify -> 5. Hardening -> 6. Sign-Off`

| Gate | Trigger | Required Before Proceeding |
| --- | --- | --- |
| **GATE-1** (Format / Contract) | Changing wire serialization (JSON -> `MemoryPack`/Protobuf), introducing `Vogen` ID storage converters, or retiring `Newtonsoft.Json` contracts | Dual-read/write compatibility plan and consumer audit approved |
| **GATE-2** (Destructive DDL / Data) | `DROP TABLE`, `DROP COLUMN`, type narrowing, lock-heavy index rebuilds, bulk `ExecuteDeleteAsync`, or irreversible backfills | Verified backup/snapshot ID, tested down-migration/restore drill, and explicit human approval |
| **GATE-3** (Production Execution) | Running migrations on staging/prod DBs, enabling `.NET 10` `AllowDuplicateProperties = false` or `UnmappedMemberHandling.Disallow` on live APIs | Lock-timeout budget, deployment order, and rollback SQL verified |

## Retry Caps & Rollback Protocol

- **Fix-Cycle Cap**: Max **2** fix cycles on failed DB migrations, lock timeouts,
  or data-conversion mismatches; max **3** cycles on serialization/query tests.
  Escalate immediately if a migration partially applies.
- **No Destructive Auto-Rollback**: Never drop newly populated columns
  automatically on rollback -- revert application code first while preserving
  additive schema (`expand-and-contract`).
- **Dry-Run Bulk Writes**: Execute a read-only `COUNT(*)` matching the exact
  predicate before running bulk `ExecuteUpdateAsync` or `ExecuteDeleteAsync`.

## Phase 1: Discover

- [ ] Target TFM confirmed within `net8.0`, `net9.0`, or `net10.0`.
- [ ] All `DbContext` registrations audited for scoped-in-singleton or `Task.WhenAll` hazards.
- [ ] All read endpoints checked for `AsNoTracking`, raw entity exposure, and unbounded `Contains` / `pageSize`.
- [ ] All raw SQL calls (`FromSqlRaw`, `ExecuteSqlRaw`, Dapper `Query*`) audited for interpolation/concatenation.
- [ ] All `JsonSerializerOptions` inspected for Minimal API vs. MVC drift and missing `JsonSerializerContext`.
- [ ] All `Newtonsoft.Json` calls inspected for `TypeNameHandling`.
- [ ] All upload/download paths audited for `file.FileName`, `16 MB` buffers, `section.Body.Length`, and missing caps.
- [ ] Custom `TextOutputFormatter`s audited for CRLF and formula injection.
- [ ] Affected tables, row counts, indexes, lock risks, and backup state recorded.

## Phase 2: Plan

- [ ] **GATE-1** approved for wire-format or ID storage contract changes.
- [ ] **GATE-2** approved for any destructive DDL, narrowing, or bulk delete.
- [ ] Migration sequenced as **expand -> dual-write/backfill -> switch reads -> contract** (separate deploy for cleanup).
- [ ] Read/write repository split and `Specification` tenant/paging guards planned.
- [ ] Native AOT hot-path SQL mapped to `[DapperAot]` instead of reflection micro-ORMs.
- [ ] Shared `ConfigureSharedJson` helper planned for both Minimal APIs and MVC.
- [ ] Backup/snapshot ID, lock-timeout setting, and rollback SQL documented.

## Phase 3: Implement

- [ ] Pooled `DbContext` for stateless HTTP; `IDbContextFactory<T>` with `await using` for workers/DataLoaders.
- [ ] Read queries use `AsNoTracking`, DTO projection, clamped `pageSize <= 100`, and bounded `Contains`.
- [ ] `SaveChangesInterceptor` injects `TimeProvider`; bulk writes use `ExecuteUpdateAsync` with explicit `UpdatedAt`.
- [ ] Manual transactions stay local to one DB and wrap `CreateExecutionStrategy().ExecuteAsync(...)`.
- [ ] Raw SQL uses `FromSql($"...")` or `[DapperAot]` parameterized `CommandDefinition`.
- [ ] Shared `ConfigureSharedJson` applies `JsonSerializerContext`, `MaxDepth`, `Disallow`, and `.NET 10` `AllowDuplicateProperties = false`.
- [ ] Polymorphic DTOs use closed `[JsonPolymorphic]` + `[JsonDerivedType]` with `FailSerialization`.
- [ ] Uploads stream via `MultipartReader` (`64--128 KB` pooled buffer, manual byte count, `Path.GetRandomFileName`, trailing-separator canonical root check).
- [ ] Downloads use `TypedResults.PhysicalFile(..., enableRangeProcessing: true)` or `SendFileAsync`.
- [ ] CSV/vCard formatters escape `\r`, `\n`, `;`, `\`, and leading `=`, `+`, `-`, `@`, `\t`.

## Phase 4: Verify

- [ ] Retry counters tracked (max **2** DDL / max **3** serialization).
- [ ] Migrations tested `up -> down -> up` against a real pinned `Testcontainers` DB (zero `UseInMemoryDatabase` false-greens).
- [ ] Dry-run `COUNT(*)` recorded for bulk updates/deletes.
- [ ] Negative tests cover SQLi, duplicate keys, unknown JSON fields, `MaxDepth`, unknown discriminators, traversal, `413`, Range `206`, and CSV/vCard escaping.

## Phase 5: Hardening

- [ ] Zero unflagged `null!`/`default!`/`!.`; concrete types `internal sealed`; DTOs immutable; zero-copy buffers on hot paths.
- [ ] Zero `Newtonsoft.Json` `TypeNameHandling` occurrences remain.
- [ ] `MemoryPack` endpoints stay strictly internal with bounded headers and Brotli limits.
- [ ] Global tenant `HasQueryFilter` or mandatory spec tenant parameters verified active.
- [ ] Uploaded files enter quarantine pending async malware scanning.
- [ ] **GATE-3** approved before production DDL or strict JSON enforcement cutover.

## Phase 6: Sign-Off & Rollback Verification

- [ ] Backup/snapshot ID, migration duration, and lock duration recorded.
- [ ] Additive rollback verified (app revert works without destructive DDL).
- [ ] Follow-up ticket opened for delayed `contract` cleanup if legacy columns/tables remain.
- [ ] Independent Pass 2 read-only audit and static data gates pass cleanly.

## Sign-Off Template

```markdown
### Migration Summary
- Target TFM: net8.0 | net9.0 | net10.0 | DB Engine: <Postgres|SqlServer|...>
- Phase Reached: <1..6> | Status: [+] COMPLETE | [ ] AWAITING GATE-<1|2|3> | [-] ESCALATED
- Fix Cycles Used: <N>/2 (DDL) | <N>/3 (serialization)
- Stop-Gates Cleared: GATE-1 [ ] GATE-2 [ ] GATE-3 [ ]
- Backup / Snapshot ID: <id or N/A>
- Schema Mode: expand-only | contract (follow-up ticket: <ref>)
- Rollback Procedure: <app revert / down-migration ref>
```
