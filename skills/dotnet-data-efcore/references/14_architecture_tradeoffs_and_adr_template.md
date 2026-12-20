# 14. Architecture Trade-Offs & ADR Template (.NET 8--10)

Elicit wire-compatibility, AOT, transaction, and upload-safety constraints
before committing to serialization formats or persistence abstractions.

## Socratic Intake Questions (Ask Before Designing)

1. **Wire Audience & Format**: Is the payload public/polyglot (`System.Text.Json`
   source-gen or `protobuf-net`/Protobuf) or tightly coupled trusted
   `.NET`-to-`.NET` internal hot path (`MemoryPack`)?
2. **Native AOT Requirement**: Must all serializers and data access compile
   under `<PublishAot>true</PublishAot>` (requiring `JsonSerializerContext` and
   `Dapper.AOT` rather than EF Core or classic reflection)?
3. **ORM vs. Micro-ORM**: Do you need change tracking, migrations, and complex
   aggregate writes (`EF Core` + `ardalis/Specification`), or high-throughput
   read projections and DB-specific CTEs/window functions (`Dapper.AOT`)?
4. **Transaction Scope**: Will writes update multiple aggregates/outbox rows
   atomically in one DB transaction (never holding DB transactions open across
   external HTTP/gRPC calls)?
5. **Query Flexibility & Formatters**: Do clients need fixed DTOs, GraphQL
   (`Hot Chocolate` + `BatchDataLoader`), bounded `?fields=` projection, or
   legacy MVC `text/csv`/`text/vcard` negotiation?
6. **File Uploads & Blobs**: Are you handling multi-MB uploads (requiring
   streaming `MultipartReader` + random filenames + quarantine) or cloud blob
   abstraction (`FluentStorage` `IBlobStorage`)?
7. **Hygiene Boundaries**: Are DTOs immutable (`sealed record`, `required init`,
   `IReadOnlyList<T>`), zero-copy (`IBufferWriter<byte>`/`PipeReader`), and free
   of `null!`/`default!`/`!.` suppressions?

## Decision Matrix

| Option | Apply When | Do NOT Apply When | Key Risk |
| --- | --- | --- | --- |
| `System.Text.Json` + `JsonSerializerContext` | Public REST APIs, config, default `.NET 8--10` | Unannotated reflection under `PublishAot` | Missing context fails at runtime on AOT |
| `protobuf-net` / Protobuf | Polyglot RPC, compact evolving wire schemas | Human-readable REST debugging | Reusing field tag numbers corrupts wire |
| `MemoryPack` | Trusted internal `.NET`-to-`.NET` measured bottleneck | Public APIs, browsers, polyglot, untrusted input | Forged collection lengths / zip-bombs |
| `EF Core` + `ardalis/Specification` | Aggregates, migrations, reusable tenant/paging specs | Native AOT hosts or returning raw entities | Tracking RAM, Cartesian joins, missing filters |
| `Dapper.AOT` | Hot SQL reads, CTEs, Native AOT, `SqlBulkCopy` | Complex tracked aggregate graphs | SQLi if concatenating un-allowlisted identifiers |
| Hybrid EF Core + `Dapper.AOT` | JIT service needing EF migrations + fast reporting SQL | Native AOT hosts | Forgetting `CurrentTransaction` |
| `Hot Chocolate` + `BatchDataLoader` | Diverse UIs needing relational graph queries | Simple cached CRUD REST endpoints | Missing depth/cost/filter allowlists |
| `FluentStorage` `IBlobStorage` | Multi-cloud or local-dev swappable blob storage | Single-vendor advanced SDK features | Hardcoded secrets or unstreamed buffers |
| Streaming `MultipartReader` | Multi-MB or untrusted file uploads | Buffering entire `IFormFile` in RAM | Traversal, LOH OOM, non-seekable `.Length` |

## Anti-Patterns to Reject Explicitly in Every ADR

- `[-]` `Newtonsoft.Json` with `TypeNameHandling.All` / `Auto` / `Objects` / `Arrays` (RCE).
- `[-]` `FromSqlRaw($"...")`, raw EF entity exposure, or unbounded `ids.Contains(...)`.
- `[-]` Trusting client `IFormFile.FileName` or reading non-seekable `Stream.Length`.
- `[-]` Using `MemoryPack` as a public/untrusted internet wire format.
- `[-]` Shipping EF Core under `<PublishAot>true</PublishAot>`.

## 1-Page MADR ADR + EARS Template

```markdown
# ADR-NNN: Data Access, Serialization & File Strategy

- **Status**: Proposed (awaiting sign-off)
- **Target Framework**: .NET 8 | .NET 9 | .NET 10
- **Publish Mode**: JIT | Native AOT (PublishAot=true)

## Context & Decision Drivers
- External vs. internal consumers (polyglot vs. .NET-only): <fill>
- Measured throughput, payload sizes, and upload caps: <fill>
- Read/write query mix and DB engine: <fill>
- Transactional / outbox atomicity needs: <fill>

## Considered Options
1. System.Text.Json source-gen + EF Core (AsNoTracking + DTO projections + Specification)
2. System.Text.Json / protobuf-net + Dapper.AOT
3. Trusted internal MemoryPack (only if bottleneck measured)
4. Hot Chocolate GraphQL + BatchDataLoader / FluentStorage

## Decision & Trade-Offs
- **Chosen Option**: <option>
- **Why Not Alternatives**: <1-2 concise sentences>
- **Accepted Downsides**: <trade-off>

## Requirements (EARS + RFC 2119)
- **REQ-01 (Ubiquitous)**: All SQL queries MUST parameterize values and allowlist dynamic identifiers.
- **REQ-02 (Unwanted Behavior)**: IF a batch ID list exceeds <max_ids>, THEN the API MUST return HTTP 400.
- **REQ-03 (Ubiquitous)**: File uploads MUST store content under server-generated names with strict byte caps.
- **REQ-04 (Where)**: WHERE PublishAot is enabled, all JSON DTOs and ProblemDetails MUST register in a JsonSerializerContext.
- **REQ-05 (Ubiquitous)**: Binary MemoryPack endpoints MUST remain strictly within authenticated internal .NET hops.

## Sign-Off Gate
- [ ] Confirmed wire format trust boundary and persistence model.
- [ ] Approved to proceed with implementation or expand-and-contract migration.
```
