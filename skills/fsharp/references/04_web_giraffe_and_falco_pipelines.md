# 04. Giraffe & Falco Web Pipelines, JSON Streaming & Security Hardening

Build functional ASP.NET Core HTTP APIs in F# 8/9/10 using Giraffe (Apache-2.0
conventions) or Falco, with fail-closed auth/CSRF chains, safe routing, chunked JSON
streaming, and Native AOT awareness.

## Contents

- [1. Giraffe Kleisli `HttpHandler` & `warbler` Deferral](#1-giraffe-kleisli-httphandler--warbler-deferral)
- [2. Falco Lightweight Functional Endpoints](#2-falco-lightweight-functional-endpoints)
- [3. Typed Routing, Native AOT & `%2F` Safety](#3-typed-routing-native-aot--2f-safety)
- [4. Auth, CSRF & Request Hardening](#4-auth-csrf--request-hardening)
- [5. JSON Serialization & Chunked Streaming](#5-json-serialization--chunked-streaming)
- [6. Anti-Patterns](#6-anti-patterns)
- [7. Checklist](#7-checklist)

## 1. Giraffe Kleisli `HttpHandler` & `warbler` Deferral

Giraffe defines:

- `HttpFunc = HttpContext -> Task<HttpContext option>`
- `HttpHandler = HttpFunc -> HttpFunc`

Compose handlers sequentially with **`>=>`** (short-circuits when
`ctx.Response.HasStarted` is true) and branch with **`choose`**. Return
`earlyReturn` to terminate a pipeline or `skipPipeline` to fall through to the next
route or ASP.NET Core middleware.

**Startup pre-evaluation trap (`warbler`)**: `GiraffeMiddleware` pre-compiles
`handler earlyReturn` **once at application startup**. Any expression evaluated
outside `fun next ctx -> ...` runs once at boot and freezes forever (for example,
`DateTimeOffset.UtcNow`, request IDs, or scoped values).

Wrap dynamic per-request handler factories in **`warbler (fun _ -> ...)`** or an
explicit `fun next ctx -> ...` lambda:

```fsharp
// Safe: evaluated on every incoming HTTP request
let utcNowHandler =
    warbler (fun _ -> text (System.DateTimeOffset.UtcNow.ToString("O")))
```

## 2. Falco Lightweight Functional Endpoints

Falco provides a direct, minimal abstraction over ASP.NET Core endpoint routing:

- `HttpHandler = HttpContext -> Task` (no `HttpFunc` continuation or `option`
  wrapper per step).
- Endpoints attach directly to ASP.NET Core `EndpointRouteBuilder` (for example,
  `get "/health" ...`, `post "/items" ...`, `mapGet` / `route` mappings via
  `UseFalco`), eliminating nested `choose` linear scans on large route tables.
- Request/response helpers (`Request`, `Response`) integrate directly with ASP.NET
  Core `HttpContext` and `System.Text.Json`.

| Dimension | Giraffe (`>=>` Kleisli) | Falco (`HttpContext -> Task`) | C# Minimal APIs + F# Core |
| --- | --- | --- | --- |
| Handler shape | `HttpFunc -> HttpContext -> Task<HttpContext option>` | `HttpContext -> Task` | Typed delegates |
| Composition | `>=>`, `choose`, `earlyReturn`, `skipPipeline` | Direct ASP.NET Core endpoint list + middleware | ASP.NET Core route groups |
| Startup trap | Pre-compiles `handler earlyReturn`; needs `warbler` | Less nested closure freezing | Framework-managed DI params |
| Native AOT | Avoid `EndpointRouting` `MakeTuple` reflection | Lower reflection surface; verify serializers | Strongest AOT/trimming support |
| Team fit | Pure F# functional HTTP pipelines | Lightweight F# ASP.NET Core APIs | Mixed C#-dominant teams |

## 3. Typed Routing, Native AOT & `%2F` Safety

- Giraffe's `routef` type-checks `PrintfFormat` route templates (`%i`, `%d`, `%f`,
  `%b`, `%O`, `%u`) at compile time.
- **Native AOT / trimming caveat**: Multi-argument `Giraffe.EndpointRouting` tuple
  builders rely on runtime reflection (`FSharpType.MakeTupleType` /
  `FSharpValue.MakeTuple`), which breaks `.NET 10` Native AOT trimming. Prefer
  Minimal APIs with typed delegates or single-parameter handlers on AOT services.
- **Path-traversal safety (`%2F`)**: Decoding `%2F` back into `/` re-enables
  `..%2F` directory traversal if passed to filesystem APIs. Always canonicalize via
  `Path.GetFullPath` and verify the resolved path starts with the intended root
  directory plus a directory separator.
- **Regex ReDoS safety (`routex`)**: Any regex route (`routex`) or `Regex(...)`
  constructor handling untrusted URLs or inputs MUST set
  `RegexOptions.NonBacktracking` or an explicit `TimeSpan` match timeout.

## 4. Auth, CSRF & Request Hardening

- **Fail-closed Auth/CSRF chains**: Place handlers *after* `UseAuthentication()` and
  `UseAuthorization()`, composing:
  `requiresAuthentication >=> authorizeByPolicyName "Admin" >=> validateCsrfToken`
  so missing/invalid auth or antiforgery tokens fail closed with **`403 Forbidden`**
  even on exceptions.
- **Request body limits**: Enforce Kestrel **`MaxRequestBodySize`** (and/or
  per-endpoint `[RequestSizeLimit]`). Header-only `Content-Length` checks miss
  chunked transfer-encoded bodies.
- **Safe content negotiation (`406`)**: Never reflect raw `Accept` header strings
  verbatim into `406 Not Acceptable` response bodies. Emit fixed canonical error
  messages and record sanitized metadata in structured logs.
- **Startup DI over service locator**: Inject dependencies at startup and enable
  `ValidateOnBuild = true` on the DI container. Avoid per-request
  `ctx.GetService<'T>()` calls, which defer missing-registration failures until live
  traffic hits that branch.

## 5. JSON Serialization & Chunked Streaming

- Register **`FsharpFriendlySerializer`** (`FSharp.SystemTextJson`) with explicitly
  pinned **`JsonFSharpOptions`** so DU and option wire schemas do not shift silently
  across package upgrades.
- Stream large JSON payloads directly to the response stream using
  **`SerializeToStreamAsync`** (chunked streaming / `WriteJsonChunkedAsync`) rather
  than materializing full `byte[]` buffers onto the Large Object Heap.
- Pool temporary serialization buffers with **`RecyclableMemoryStreamManager`** when
  buffering is unavoidable.

## 6. Anti-Patterns

- `[-]` Evaluating `DateTimeOffset.UtcNow`, random IDs, or scoped values outside
  `warbler` / `fun next ctx ->` inside Giraffe handlers.
- `[-]` Untimeouted backtracking regexes in `routex` or `Regex(...)`.
- `[-]` Reflecting raw `Accept` headers verbatim in `406` bodies.
- `[-]` Using header-only `Content-Length` checks instead of Kestrel
  `MaxRequestBodySize`.
- `[-]` Calling `ctx.GetService<'T>()` per request instead of startup DI.
- `[-]` Using `Giraffe.EndpointRouting` multi-arg `MakeTuple` reflection under
  `PublishAot=true`.
- `[-]` Trusting decoded `%2F` route parameters in filesystem calls without root
  canonicalization.

## 7. Checklist

- `[+]` Dynamic per-request Giraffe logic wrapped in `warbler` or `fun next ctx ->`.
- `[+]` Fail-closed Auth/CSRF `>=>` chains placed after `UseAuthentication`/`UseAuthorization`.
- `[+]` Kestrel `MaxRequestBodySize` enforced; `406` error bodies use fixed canonical strings.
- `[+]` Regex routes and `Regex(...)` specify `NonBacktracking` or explicit `TimeSpan` timeout.
- `[+]` Decoded `%2F` route values canonicalized and root-checked before I/O.
- `[+]` JSON streamed via `SerializeToStreamAsync` with pinned `JsonFSharpOptions`.
- `[+]` Dependencies wired at startup with `ValidateOnBuild = true`.
