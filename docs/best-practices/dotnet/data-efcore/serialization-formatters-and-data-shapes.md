# Serialization, Custom Formatters & Data Shapes

- **Domain**: `data-and-serialization`
- **Target Scope**: `.NET 8.0` / `.NET 9.0` / `.NET 10.0` (Max `.NET 10` cap)
- **Side**: ASP.NET Core Server + C# Client Pair
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md)
- **Primary Evidence**: `INV-002/04`, `INV-003/04`, `INV-005/02`, `INV-007/01`

## 1. Context & When to Apply

Apply this guide whenever designing wire serialization contracts, custom MVC/Minimal API formatters, file upload/download endpoints, or strongly typed identifiers across ASP.NET Core APIs and C# clients.

- **Public/REST JSON APIs**: `System.Text.Json` with source-generated `JsonSerializerContext`, shared options across Minimal APIs & MVC, and `.NET 10` strict parsing (`AllowDuplicateProperties = false`).
- **Large File Uploads/Downloads**: Stream with `MultipartReader` / `SendFileAsync` / `enableRangeProcessing: true`; reserve `IFormFile` strictly for small bounded payloads.
- **Ultra-Low-Latency Internal Binary RPC**: `MemoryPack` on `PipeWriter`/`PipeReader` only when both ends are trusted .NET services.

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Practice | Correctness | Security | Perf / Memory | Maintainability / AOT | Ops / Licensing |
| --- | --- | --- | --- | --- | --- | --- | --- |
| BP-01 | `[+]` | `System.Text.Json` Source-Gen + Dual `JsonOptions` + `.NET 10` Strictness | Zero Minimal/MVC contract drift | Blocks dup-key smuggling & mass assignment | Eliminates reflection metadata allocs | Fully Native AOT safe | Built-in BCL, zero deps |
| BP-02 | `[+]` | Closed Polymorphism (`[JsonPolymorphic]` + `[JsonDerivedType]`) | Exhaustive type mapping | Explicit allowlist (no `$type` RCE) | Fast cached converter dispatch | Clean versioned discriminators | Safe schema evolution |
| BP-03 | `[+]` | Unbuffered `MultipartReader` Streaming Uploads (Bounded) | Counts bytes manually (no `.Length` bug) | Magic-byte check + random storage name + cap | O(chunk) memory vs. temp-disk/LOH | Clear pipeline control | Scales to multi-GB uploads |
| BP-04 | `[+]` | `SendFileAsync` / `TypedResults.PhysicalFile` (`enableRangeProcessing`) | Full HTTP `206` + ETag / `If-Range` | Validate canonical path before send | Kernel zero-copy DMA path | One-line framework API | Minimal CPU/GC egress cost |
| BP-05 | `[+]` | `Vogen` Strongly Typed IDs with AOT JSON Source-Gen | Prevents swapped `Guid`/`int` IDs | Enforces domain invariants at parse | Struct wrapper (zero heap alloc) | Emits JSON/EF converters at build time | MIT, clean APIs |
| CP-01 | `[ ]` | `MemoryPack` Binary Formatters & `PipeWriter`/`PipeReader` Streaming | Strict C#-only schema versioning | Validate collection header length! | Near-memcpy zero-copy speed | MIT, AOT-safe | Trusted .NET-to-.NET internal only |
| CP-02 | `[ ]` | Custom `TextOutputFormatter` (e.g., CSV / vCard) | Proper charset & content-type negotiation | MUST strip CRLF & formula chars (`=+-@`) | Low alloc with `StringBuilder` | MVC-only pipeline hook | Use only for required export formats |
| AP-01 | `[-]` | `Newtonsoft.Json` with `TypeNameHandling.All` / `Auto` | Instantiates arbitrary CLR types | **Critical RCE vulnerability** | Higher alloc/CPU vs. STJ | Breaks Native AOT/trimming | Legacy migration debt |
| AP-02 | `[-]` | `IFormFile` `Path.Combine(folder, file.FileName)` (`iform-file`) | Overwrites colliding names | **Critical path traversal RCE/write** | Buffers memory/disk unbounded | Missing size/AV guards | Security blocker |
| AP-03 | `[-]` | `.NET 9` `FileManagerService` Upload Bugs (16 MB Buffer / `.Length`) | `section.Body.Length` throws on non-seekable stream | Missing CT & `IsCanceled` check | 16 MB/upload LOH thrash | Fixed filename collisions | Fails under concurrency |
| AP-04 | `[-]` | Unsanitized `VcardOutputFormatter` Interpolation (`CRLF` Injection) | Breaks parser boundaries | Injects arbitrary vCard/header fields | String interpolation churn | Subtle localization bugs | Data-integrity/security defect |

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### BP-01: `[+]` `System.Text.Json` Source-Gen + Dual `JsonOptions` + `.NET 10` Strictness

- **Why Best Practice**: ASP.NET Core configures Minimal APIs (`Http.Json.JsonOptions`) and MVC (`Mvc.JsonOptions`) independently (`INV-005/02` P01). Configuring both from one helper prevents silent serialization drift, attaching `JsonSerializerContext` enables Native AOT (`INV-002/04` P08, `INV-003/04` P01), and `.NET 10`'s `AllowDuplicateProperties = false` plus `JsonUnmappedMemberHandling.Disallow` close duplicate-key smuggling and unexpected-field mass assignment.
- **Why Not Alternatives**: Configuring only `AddControllers().AddJsonOptions(...)` leaves Minimal APIs and OpenAPI metadata on default settings; reflection-based `JsonSerializer` fails trimming/AOT.

```csharp
static void ConfigureSharedJson(JsonSerializerOptions o)
{
    o.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.AllowDuplicateProperties = false; // .NET 10: reject duplicate-key smuggling
    o.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
    o.MaxDepth = 32;
    o.TypeInfoResolverChain.Insert(0, AppJsonContext.Default);
}

builder.Services.ConfigureHttpJsonOptions(o => ConfigureSharedJson(o.SerializerOptions));
builder.Services.AddControllers().AddJsonOptions(o => ConfigureSharedJson(o.JsonSerializerOptions));
```

### BP-02: `[+]` Closed Polymorphism (`[JsonPolymorphic]` + `[JsonDerivedType]`)

- **Why Best Practice**: Closed compile-time allowlists (`INV-005/02` P04) support discriminated JSON unions (webhooks, domain events) safely under Native AOT while rejecting unknown type discriminators cleanly.
- **Why Not Alternatives**: Custom `$type` reflection deserializers or `Newtonsoft.Json` `TypeNameHandling` allow attackers to construct arbitrary gadget types from JSON payloads.

```csharp
[JsonPolymorphic(
    TypeDiscriminatorPropertyName = "kind",
    UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(PaymentSettled), "payment_settled")]
[JsonDerivedType(typeof(PaymentFailed), "payment_failed")]
public abstract record PaymentEvent(Guid EventId, DateTimeOffset OccurredAt);

public sealed record PaymentSettled(Guid EventId, DateTimeOffset OccurredAt, decimal Amount)
    : PaymentEvent(EventId, OccurredAt);
public sealed record PaymentFailed(Guid EventId, DateTimeOffset OccurredAt, string Reason)
    : PaymentEvent(EventId, OccurredAt);
```

### BP-03: `[+]` Unbuffered `MultipartReader` Streaming Uploads (Bounded)

- **Why Best Practice**: Disabling form model binding and streaming sections through `MultipartReader` (`INV-003/04` P03) keeps memory usage at O(chunk) (e.g., `64 KB` pooled buffer), validates file magic bytes before committing, generates random server-side storage names, and counts exact bytes read.
- **Why Not Alternatives**: Default `IFormFile` buffering spills large payloads to temp disk or memory, creating easy disk/OOM exhaustion attacks.

```csharp
const long MaxFileBytes = 50L * 1024 * 1024;
var reader = new MultipartReader(boundary, request.Body);
var buf = ArrayPool<byte>.Shared.Rent(64 * 1024);
try
{
    while (await reader.ReadNextSectionAsync(ct) is { } section)
    {
        if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var cd)
            || !cd.IsFileDisposition()) continue;

        var safeName = Path.GetRandomFileName(); // never trust cd.FileName!
        var destPath = Path.GetFullPath(Path.Combine(quarantineRoot, safeName));
        if (!destPath.StartsWith(quarantineRoot, StringComparison.Ordinal))
            return Results.BadRequest("Invalid target path.");

        long total = 0;
        await using var outFile = File.Create(destPath);
        int read;
        while ((read = await section.Body.ReadAsync(buf.AsMemory(0, 64 * 1024), ct)) > 0)
        {
            total += read;
            if (total > MaxFileBytes) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            await outFile.WriteAsync(buf.AsMemory(0, read), ct);
        }
    }
    return Results.Accepted();
}
finally { ArrayPool<byte>.Shared.Return(buf); }
```

### BP-04: `[+]` `SendFileAsync` / `TypedResults.PhysicalFile` (`enableRangeProcessing`)

- **Why Best Practice**: Delegating static file downloads to `TypedResults.PhysicalFile(..., enableRangeProcessing: true)` or `HttpResponse.SendFileAsync` (`INV-003/04` P05, P06) leverages OS kernel zero-copy paths (`sendfile` / `TransmitFile`), handles HTTP `206 Partial Content`, `ETag`, and `If-Range` automatically, and avoids pulling file bytes onto the managed heap.
- **Why Not Alternatives**: `File.ReadAllBytesAsync` copies the entire file into LOH per request.

```csharp
app.MapGet("/files/{id:guid}", [Authorize] async (Guid id, FileCatalog catalog, CancellationToken ct) =>
{
    var meta = await catalog.FindAsync(id, ct);
    if (meta is null) return Results.NotFound();
    return TypedResults.PhysicalFile(
        meta.CanonicalPath,
        meta.ContentType,
        meta.DownloadName,
        lastModified: meta.UpdatedAt,
        entityTag: new EntityTagHeaderValue($"\"{meta.ETag}\""),
        enableRangeProcessing: true);
});
```

### BP-05: `[+]` `Vogen` Strongly Typed IDs with AOT JSON Source-Gen

- **Why Best Practice**: Wrapping primitive IDs (`Guid`/`int`) in source-generated `Vogen` structs (`INV-007/01` P01, P02) catches swapped parameters (`OrderId` vs. `CustomerId`) at compile time with zero heap allocation and generates AOT-safe `System.Text.Json` converters and EF Core value converters.
- **Why Not Alternatives**: Raw `Guid`/`int` IDs let bugs silently pass type checking and produce subtle cross-entity data corruption.

```csharp
[ValueObject<Guid>(conversions: Conversions.SystemTextJson | Conversions.EfCoreValueConverter)]
public readonly partial struct OrderId
{
    private static Validation Validate(Guid value)
        => value == Guid.Empty ? Validation.Invalid("OrderId cannot be empty.") : Validation.Ok;
}
```

### CP-01: `[ ]` `MemoryPack` Binary Formatters & `PipeWriter`/`PipeReader` Streaming

- **Apply Only When**: Communicating between tightly coupled, trusted .NET-to-.NET internal services where JSON/Protobuf CPU overhead is measured as a bottleneck.
- **Do NOT Apply When**: Exposing public APIs, polyglot services, or accepting unvalidated external binary payloads.
- **Why Conditional**: `MemoryPack` (`INV-002/04` P06, P07; `INV-005/02` P02) writes directly to `Response.BodyWriter` with near-zero allocations, **but** `MemoryPackStreamingSerializer.DeserializeAsync` reads a 4-byte collection header (`length`) before looping -- untrusted clients can trigger huge allocations or truncation errors unless `length` and payload size are bounded.

### CP-02: `[ ]` Custom `TextOutputFormatter` (e.g., CSV / vCard)

- **Apply Only When**: Supporting legacy MVC content negotiation (`Accept: text/csv` or `text/vcard`).
- **Do NOT Apply When**: Using Minimal APIs (prefer custom `IResult`) or returning untrusted user strings without strict escaping.
- **Why Conditional**: Requires explicit CRLF stripping (`\r`, `\n`), CSV formula-injection neutralization (prefix `'`, or quote cells starting with `=`, `+`, `-`, `@`), and bounded output streaming.

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### AP-01: `[-]` `Newtonsoft.Json` with `TypeNameHandling.All` / `Auto`

- **What It Looks Like**: Enabling `TypeNameHandling = TypeNameHandling.All` (or `Objects`/`Auto`) in MVC/client serializer settings (`INV-005/02` P04).
- **Why It Is a Bad Practice**: Well-known **critical RCE vector** allowing arbitrary gadget instantiation via `$type`; also higher allocations and breaks Native AOT.
- **Replace With**: BP-01 (`System.Text.Json` source-gen) + BP-02 (`[JsonPolymorphic]` allowlist).

### AP-02: `[-]` `IFormFile` `Path.Combine(folder, file.FileName)` (`iform-file`)

- **What It Looks Like**: `dodyg/practical-aspnetcore` `minimal-api/iform-file/Program.cs` L31 passes untrusted `file.FileName` straight into `Path.Combine(folder, file.FileName)` with no size/auth/AV guard (`INV-003/04` P02).
- **Why It Is a Bad Practice**: Path traversal (`../../appsettings.json` or rooted path) overwrites arbitrary files on the server.
- **Replace With**: BP-03 (`MultipartReader` streaming + `Path.GetRandomFileName()` + canonical prefix check + magic-byte validation + size cap).

### AP-03: `[-]` `.NET 9` `FileManagerService` Upload Bugs (`16 MB` Buffer / `.Length`)

- **What It Looks Like**: `dotnet/AspNetCore.Docs` `FileManagerSample/FileManagerService.cs` (`INV-003/04` P04) allocates `16 * 1024 * 1024` bytes per upload, reads `section.Body.Length` on a non-seekable `MultipartReaderStream`, writes to a fixed filename, and omits `CancellationToken` / `readResult.IsCanceled` in its `PipeReader` loop.
- **Why It Is a Bad Practice**: LOH thrashing under concurrent uploads, `NotSupportedException` / incorrect byte accounting, silent overwrites, and hung cancellation.
- **Replace With**: BP-03 (`64-128 KB` pooled buffer, manual byte counter, random quarantine filename, `CancellationToken`).

### AP-04: `[-]` Unsanitized `VcardOutputFormatter` Interpolation (`CRLF` Injection)

- **What It Looks Like**: `dotnet/AspNetCore.Docs` `VcardOutputFormatter.cs` L59-L60 interpolates raw `FirstName`/`LastName` directly into `AppendLine(...)` (`INV-005/02` P02).
- **Why It Is a Bad Practice**: Embedded `\r`/`\n` injects forged vCard properties (or CSV rows/formulas), corrupting downstream address books and spreadsheets.
- **Replace With**: Strip/escape `\r`, `\n`, `;`, `\` in vCard fields and neutralize leading `=`, `+`, `-`, `@` in CSV exports before writing.

## 5. Production Hardening & Review Checklist

- `[ ]` Share one `JsonSerializerOptions` configuration across Minimal APIs and MVC with `JsonSerializerContext`, `MaxDepth`, and `UnmappedMemberHandling.Disallow`.
- `[ ]` Enable `AllowDuplicateProperties = false` on security-sensitive `.NET 10` JSON endpoints.
- `[ ]` Ban `Newtonsoft.Json` `TypeNameHandling` across all services and clients.
- `[ ]` Replace `file.FileName` with generated server-side names and verify `Path.GetFullPath(...)` starts with the intended root directory.
- `[ ]` Cap upload size, verify magic bytes, and queue async malware scanning before serving uploaded files.
- `[ ]` Use `enableRangeProcessing: true` / `SendFileAsync` for static disk files instead of `ReadAllBytesAsync`.
- `[ ]` Escape CRLF/control characters in custom text formatters (vCard, CSV, logs).

## 6. Source Citations

- `INV-002/04`: INV-002/04: Zero-Copy & High-Perf Techniques
- `INV-003/04`: INV-003/04: Data Shapes, Chunks & Streams
- `INV-005/02`: INV-005/02: Serializers, Deserializers & EF Core Mapping
- `INV-007/01`: INV-007/01: Framework Enablers Catalog
