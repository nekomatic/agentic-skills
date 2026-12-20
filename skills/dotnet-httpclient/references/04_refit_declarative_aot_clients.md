# 04. Refit Declarative REST Clients & Native AOT

## Contents

- [1. Source-Gen Registration & Native AOT](#1-source-gen-registration--native-aot)
- [2. Routes, Queries, Formatters & Delimiters](#2-routes-queries-formatters--delimiters)
- [3. Headers, Auth, Handler Order & Buffering](#3-headers-auth-handler-order--buffering)
- [4. Streaming, NDJSON Uploads & Per-Call Timeouts](#4-streaming-ndjson-uploads--per-call-timeouts)
- [5. Multipart Uploads & Form Fields](#5-multipart-uploads--form-fields)
- [6. Serialization & `JsonSerializerContext`](#6-serialization--jsonserializercontext)
- [7. `IApiResponse<T>`, Error Policies & `ServerRetryHints`](#7-iapiresponset-error-policies--serverretryhints)
- [8. Bounded Continuation Paging & Metrics Tags](#8-bounded-continuation-paging--metrics-tags)
- [9. Testing With `Refit.Testing` `StubHttp`](#9-testing-with-refittesting-stubhttp)
- [10. Analyzers, Reflection Fallback & Pitfalls](#10-analyzers-reflection-fallback--pitfalls)

## 1. Source-Gen Registration & Native AOT

For DI services on `.NET 8/9/10`, use Refit's source-generated registration
(`AddRefitGeneratedClient<T>` paired with a `JsonSerializerContext`) so
`<PublishAot>true</PublishAot>` emits zero reflection fallback or `IL2026` /
`IL3050` warnings. Reserve standalone `RestService.ForGenerated<T>(http, settings)`
strictly for short-lived CLIs or unit tests without Generic Host / DI, and
always dispose the owned `HttpClient` / `SocketsHttpHandler`.

```csharp
[JsonSerializable(typeof(PersonDto))]
internal sealed partial class PeopleJsonContext : JsonSerializerContext;

var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    MaxDepth = 32,
    TypeInfoResolverChain = { PeopleJsonContext.Default }
};

builder.Services.AddRefitGeneratedClient<IPeopleApi>(new RefitSettings
{
    ContentSerializer = new SystemTextJsonContentSerializer(jsonOptions)
})
.ConfigureHttpClient(c => c.BaseAddress = new Uri("https://people.internal/"));
```

## 2. Routes, Queries, Formatters & Delimiters

- Bind dynamic parameters with `[Query]`, `[AliasAs]`, and explicit
  `CollectionFormat` (`Multi` vs. `Csv`) -- never interpolate raw strings into
  route templates (`[Get("/items?q={q}")]`).
- Customize `DateOnly`, enums, or strongly typed IDs via a single
  `IUrlParameterFormatter` using `CultureInfo.InvariantCulture`.
- Fix every `QueryDelimiterDiagnostics` analyzer warning (malformed `&`/`#`/`?`
  delimiters or duplicate keys) instead of suppressing it.

## 3. Headers, Auth, Handler Order & Buffering

- Put constant non-secret headers in `[Headers("Accept: application/json")]`.
  Never embed secrets in static `[Headers("Authorization: Bearer ...")]`.
- Inject bearer tokens dynamically inside a transient `DelegatingHandler`
  registered **after** (inner to) `AddStandardResilienceHandler`, so retries
  refresh expired tokens.
- Allowlist permitted dynamic header keys before forwarding any dictionary to
  `[HeaderCollection]` (prevents header injection/spoofing), and reject `\r`/`\n`
  in caller-supplied header values.
- When retrying requests with forward-only `HttpContent` streams, disable
  retries on that endpoint or buffer **only** small bounded payloads
  (e.g., `<= 64 KB`) inside a `BufferingHandler`.

## 4. Streaming, NDJSON Uploads & Per-Call Timeouts

- Return `Task<HttpResponseMessage>` or `Task<IApiResponse<Stream>>` for large
  downloads, `using`-dispose promptly, and copy with a hard byte ceiling.
- Avoid buffering large arrays into one JSON string; stream newline-delimited
  JSON (`application/x-ndjson`) via a custom `HttpContent` subclass writing
  UTF-8 lines with `JsonSerializer.SerializeAsync(stream, item, typeInfo, ct)`
  and `TryComputeLength` returning `false`.
- Configure `AutomaticDecompression = DecompressionMethods.Brotli | DecompressionMethods.GZip`
  on `SocketsHttpHandler` rather than decompressing manually.
- Override per-call timeouts using `[Property("Timeout")] TimeSpan timeout`
  consumed by a `DelegatingHandler` with a linked `CancellationTokenSource` --
  never mutate `HttpClient.Timeout` after the first request.

## 5. Multipart Uploads & Form Fields

- Use `[Multipart]` with `StreamPart` (never `ByteArrayPart` for large files)
  to avoid LOH spikes.
- Sanitize filenames with `Path.GetFileName(fileName)` and strip control chars
  to block `Content-Disposition` / CRLF boundary injection.
- Disable retries on forward-only streaming `[Multipart]` uploads (a consumed
  stream throws or sends 0 bytes on retry).
- Use `[Body(BodySerializationMethod.UrlEncoded)] IReadOnlyDictionary<string, string>`
  for OAuth token or legacy form endpoints.

## 6. Serialization & `JsonSerializerContext`

- Register every request and response DTO on a `JsonSerializerContext`.
- Set `MaxDepth = 32` and (on `.NET 10`) `AllowDuplicateProperties = false` for
  strict parsing of untrusted upstream JSON.
- Never mutate an already-used/frozen `JsonSerializerOptions` instance (throws
  `InvalidOperationException`). Clone first with `new JsonSerializerOptions(existing)`
  and insert the context into `TypeInfoResolverChain`.
- Avoid `NewtonsoftJsonContentSerializer` in greenfield `.NET 8/9/10` AOT apps.
- If implementing a custom `IHttpContentSerializer` (XML/MessagePack), enforce
  payload size bounds before allocating deserialization buffers.

## 7. `IApiResponse<T>`, Error Policies & `ServerRetryHints`

Return `IApiResponse<T>` on expected `4xx` flows to avoid exception overhead,
always wrap in `using`, and distinguish three separate failure states:
- `IsReceived == false`: transport/network failure before a response arrived.
- `IsSuccessStatusCode == false`: non-2xx HTTP status code.
- `IsSuccessful == false` (with HTTP 200): JSON deserialization failure.

Customize `RefitSettings.ExceptionFactory` when returning `Task<T>` so failed
calls never leak raw upstream HTML/JSON bodies or secrets into exception
messages or API responses. Clamp `ServerRetryHints` / `Retry-After` delays to
`<= 15--30s` and disable retries on unsafe `POST` calls without idempotency keys.

## 8. Bounded Continuation Paging & Metrics Tags

- Guard continuation-token `IAsyncEnumerable<T>` loops with **both** an
  explicit `maxPages` cap and a repeated-token equality check
  (`string.Equals(next, token, StringComparison.Ordinal)`), and annotate the
  token parameter with `[EnumeratorCancellation]`.
- Emit OpenTelemetry metrics using Refit's low-cardinality static route
  template (`req.Options.TryGetValue(HttpRequestOptions.RestMethodInfo, out var info) ? info.RelativePath : "unknown"`),
  never expanded runtime URLs containing IDs or query strings.

## 9. Testing With `Refit.Testing` `StubHttp`

Test real Refit interfaces, routes, headers, and `JsonSerializerContext`
round-trips through `Refit.Testing` `StubHttp` instead of mocking `I*Api`:

```csharp
using var stub = new StubHttp();
stub.OnGet("/orders/42")
    .RespondSequence(
        RetryReply.Status(HttpStatusCode.ServiceUnavailable),
        RetryReply.Json(new OrderDto(42, "OK")));
```

Wire `stub.CreateHandler()` as the primary handler beneath real
`AddStandardResilienceHandler(o => o.Retry.Delay = TimeSpan.Zero)` to verify
transient `503`/`429` recovery and cancellation via `NetworkBehavior` with zero
`Task.Delay` flakiness.

## 10. Analyzers, Reflection Fallback & Pitfalls

- Enable `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` in CI for
  `RefitInterfaceAnalyzer` and `QueryDelimiterDiagnostics`.
- Audit `FallbackExplanation` diagnostics so no interface silently falls back
  to runtime reflection under Native AOT.
- Never swallow `ApiException` silently (`catch (ApiException) { return null; }`)
  because it hides `401`, `429`, and `500` outages.
- Add `CancellationToken` to every Refit interface method.
