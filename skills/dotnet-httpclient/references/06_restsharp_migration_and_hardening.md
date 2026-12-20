# 06. `RestSharp` v107+ Hardening & Migration

## Contents

- [1. Wrapping `IHttpClientFactory` Safely](#1-wrapping-ihttpclientfactory-safely)
- [2. Typed Requests, Serialization & Timeouts](#2-typed-requests-serialization--timeouts)
- [3. Hardening Authenticators (Eliminating `.Result`)](#3-hardening-authenticators-eliminating-result)
- [4. File Uploads, Bounded Downloads & Interceptors](#4-file-uploads-bounded-downloads--interceptors)
- [5. Migrating RestSharp to Typed `HttpClient` or `Refit`](#5-migrating-restsharp-to-typed-httpclient-or-refit)

## 1. Wrapping `IHttpClientFactory` Safely

Starting with v107, `RestSharp` (`Apache-2.0`) wraps `HttpClient` internally.
Never instantiate `new RestClient(url)` per request or inside static helpers.
Register a named `HttpClient` with `SocketsHttpHandler` (`PooledConnectionLifetime`,
`AllowAutoRedirect = false`, `UseCookies = false`) and `AddStandardResilienceHandler`,
then pass the factory-managed `HttpClient` into `new RestClient(httpClient, ...)`.

```csharp
builder.Services.AddHttpClient("ProductsApi", client =>
{
    client.BaseAddress = new Uri("https://api.products.internal/");
    client.Timeout = TimeSpan.FromSeconds(30);
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(2),
    ConnectTimeout = TimeSpan.FromSeconds(5),
    AllowAutoRedirect = false,
    UseCookies = false
})
.AddStandardResilienceHandler(o => o.Retry.DisableForUnsafeHttpMethods());

builder.Services.AddTransient(sp =>
{
    var http = sp.GetRequiredService<IHttpClientFactory>().CreateClient("ProductsApi");
    return new RestClient(
        http,
        options: new RestClientOptions { Timeout = TimeSpan.FromSeconds(30) },
        configureSerialization: s => s.UseSystemTextJson(new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            MaxDepth = 32,
            TypeInfoResolverChain = { ProductsJsonContext.Default }
        }));
});
```

Do not mutate `client.DefaultRequestHeaders` per user; set per-request headers
on `RestRequest` or inside a transient `DelegatingHandler` attached to the
named `IHttpClientBuilder`.

## 2. Typed Requests, Serialization & Timeouts

- Use `.AddUrlSegment("id", id)` (e.g., `"api/products/{id}"`) and
  `.AddQueryParameter(...)` instead of string interpolation so parameters encode
  safely and route templates remain low-cardinality.
- Prefer `ExecuteGetAsync<T>` / `ExecutePostAsync<T>` over throwing shorthands
  when inspecting `response.IsSuccessful`, `response.StatusCode`, and
  `response.ErrorException` explicitly without leaking `response.Content`.
- Configure explicit `JsonSerializerOptions` via `UseSystemTextJson(...)` with
  a `JsonSerializerContext` if trimming or AOT is needed.
- Always pass `CancellationToken` to every async call and set a finite timeout
  on `RestClientOptions` (never leave infinite timeouts on network calls).
- Clamp pagination (`pageSize <= 100`) and return immutable `sealed record` DTOs
  (no `null!` / `default!` suppressions).

## 3. Hardening Authenticators (Eliminating `.Result`)

Built-in authenticators (`JwtAuthenticator`, `HttpBasicAuthenticator`,
`OAuth2AuthorizationRequestHeaderAuthenticator`) simplify static credentials,
but **never** call `.GetToken(...).Result` inside a factory constructor
(causes thread-pool starvation and deadlocks), and never construct
`new RestClient(tokenUrl)` inside token-acquisition helpers.

Instead:
- Prefer a transient `DelegatingHandler` registered **inner** to
  `AddStandardResilienceHandler` that fetches/caches tokens asynchronously with
  `IHttpClientFactory` and `TimeProvider`, setting
  `request.Headers.Authorization` only on allowlisted `https://` hosts.
- If retaining a RestSharp `AuthenticatorBase`, implement `GetAuthenticationParameter`
  asynchronously using an injected factory-backed token client and `SemaphoreSlim`
  refresh coordination.

## 4. File Uploads, Bounded Downloads & Interceptors

- Use `AddFile` with a stream factory and sanitized `Path.GetFileName(fileName)`
  for multipart uploads; disable retries on forward-only file streams.
- Avoid `DownloadDataAsync` (unbounded `byte[]` allocation) for large or
  untrusted files. Use `DownloadStreamAsync` (or underlying `HttpClient` with
  `HttpCompletionOption.ResponseHeadersRead`) and enforce a hard byte ceiling
  while copying to disk/pipe.
- In `RestSharp.Interceptors.Interceptor` overrides (`BeforeRequest` /
  `AfterRequest`), log `request.Resource` (the route template) and
  `response.ResponseUri?.GetLeftPart(UriPartial.Path)` -- never log full query
  strings, `Authorization` headers, or raw response bodies.

## 5. Migrating RestSharp to Typed `HttpClient` or `Refit`

| RestSharp Pattern | Typed `HttpClient` Equivalent | Source-Gen `Refit` Equivalent |
| --- | --- | --- |
| `new RestRequest("api/items/{id}").AddUrlSegment("id", id)` | `$"api/items/{Uri.EscapeDataString(id)}"` | `[Get("/api/items/{id}")]` |
| `.AddQueryParameter("q", q)` | `QueryHelpers.AddQueryString(...)` | `[Query("q")] string q` |
| `.AddJsonBody(dto)` | `PostAsJsonAsync(..., typeInfo, ct)` | `[Body] CreateItemRequest dto` |
| `ExecuteGetAsync<T>` + `IsSuccessful` | `using var resp = await SendAsync(...)` | `using var resp = await api.GetAsync(...)` (`IApiResponse<T>`) |
| `Interceptor` | `DelegatingHandler` | `DelegatingHandler` |
| Built-in XML serializer | Custom reader (DTD prohibited) | Custom `IHttpContentSerializer` |

Migrate one client interface at a time behind unit tests using
`StubHttpMessageHandler` or `Refit.Testing` `StubHttp` before removing the
`RestSharp` dependency.
