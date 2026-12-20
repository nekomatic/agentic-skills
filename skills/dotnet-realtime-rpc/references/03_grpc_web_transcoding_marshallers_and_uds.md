# 03: gRPC-Web, JSON Transcoding, Marshallers, UDS & DoS Diffs (.NET 8--10)

- **Side**: Server + Client (`S+C`)
- **Upstream Baseline**: `grpc/grpc-dotnet` (`master @ 7c1a477`, Apache-2.0)

## Contents

- [1. gRPC-Web & Blazor WebAssembly Clients](#1-grpc-web--blazor-webassembly-clients)
- [2. JSON Transcoding, Reflection Gating & Health Checks](#2-json-transcoding-reflection-gating--health-checks)
- [3. Gzip Compression & Zero-Copy Custom Marshallers](#3-gzip-compression--zero-copy-custom-marshallers)
- [4. Unix Domain Sockets & Multi-Transport Hosting](#4-unix-domain-sockets--multi-transport-hosting)
- [5. gRPC DoS & Hardening Diffs](#5-grpc-dos--hardening-diffs)

## 1. gRPC-Web & Blazor WebAssembly Clients

Browsers cannot access raw HTTP/2 framing or trailers. Opt in per service with
`.EnableGrpcWeb()` and explicit CORS origin allowlists (do **not** use
`DefaultEnabled = true` globally). gRPC-Web supports unary and server streaming
only in browsers (no client or duplex streaming).

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();
builder.Services.AddCors(options =>
{
    options.AddPolicy("BlazorOrigins", policy =>
    {
        policy.WithOrigins("https://app.example.com")
              .WithHeaders("Content-Type", "X-Grpc-Web", "X-User-Agent", "Authorization")
              .WithExposedHeaders("Grpc-Status", "Grpc-Message", "Grpc-Encoding", "Grpc-Accept-Encoding");
    });
});

var app = builder.Build();
app.UseRouting();
app.UseCors("BlazorOrigins");
app.UseGrpcWeb(new GrpcWebOptions { DefaultEnabled = false });
app.UseAuthentication();
app.UseAuthorization();

app.MapGrpcService<WeatherService>()
   .EnableGrpcWeb()
   .RequireCors("BlazorOrigins");

app.Run();
```

Blazor WASM C# client setup:

```csharp
using Grpc.Net.Client;
using Grpc.Net.Client.Web;
using Microsoft.Extensions.DependencyInjection;

builder.Services.AddSingleton(_ =>
{
    var httpHandler = new GrpcWebHandler(GrpcWebMode.GrpcWeb, new HttpClientHandler());
    var channel = GrpcChannel.ForAddress(
        "https://api.example.com",
        new GrpcChannelOptions { HttpHandler = httpHandler });
    return new WeatherForecasts.WeatherForecastsClient(channel);
});
```

## 2. JSON Transcoding, Reflection Gating & Health Checks

Expose REST/JSON endpoints from `.proto` `google.api.http` annotations using
`AddJsonTranscoding`, register standard Kubernetes/Envoy health probes via
`AddGrpcHealthChecks`, and restrict `MapGrpcReflectionService` strictly to
Development (or an authenticated admin policy).

```csharp
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc().AddJsonTranscoding();
builder.Services.AddGrpcReflection();
builder.Services.AddGrpcHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"]);

builder.Services.Configure<HealthCheckPublisherOptions>(options =>
{
    options.Delay = TimeSpan.Zero;
    options.Period = TimeSpan.FromSeconds(10);
});

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapGrpcService<OrdersGrpcService>();
app.MapGrpcHealthChecksService();

if (app.Environment.IsDevelopment())
{
    app.MapGrpcReflectionService();
}

app.Run();
```

Separate fast liveness checks (`tags: ["live"]`) from slow dependency
readiness probes to avoid cascading pod restarts.

## 3. Gzip Compression & Zero-Copy Custom Marshallers

Use `CompressionLevel.Fastest` (avoid `SmallestSize` under CPU load) only for
compressible text/JSON payloads, never compress responses mixing
attacker-controlled input with secrets (BREACH mitigation), and remember
`MaxReceiveMessageSize` validates the **decompressed** payload size.

```csharp
using System.IO.Compression;
using Grpc.Core;

builder.Services.AddGrpc(options =>
{
    options.ResponseCompressionAlgorithm = "gzip";
    options.ResponseCompressionLevel = CompressionLevel.Fastest;
    options.MaxReceiveMessageSize = 2 * 1024 * 1024;
});

var headers = new Metadata { { "grpc-internal-encoding-request", "gzip" } };
var reply = await client.SendReportAsync(
    report,
    new CallOptions(headers: headers, deadline: DateTime.UtcNow.AddSeconds(10), cancellationToken: ct));
```

Zero-copy custom `Marshaller<T>` using `context.GetBufferWriter()` and
`context.PayloadAsReadOnlySequence()` instead of `PayloadAsNewBuffer()`:

```csharp
using System.Buffers;
using System.Text.Json;
using Grpc.Core;

internal static class JsonMarshallerFactory
{
    public static Marshaller<T> Create<T>(JsonSerializerOptions options) =>
        new(
            serializer: (value, context) =>
            {
                var writer = context.GetBufferWriter();
                using var jsonWriter = new Utf8JsonWriter(writer);
                JsonSerializer.Serialize(jsonWriter, value, options);
                context.Complete();
            },
            deserializer: context =>
            {
                ReadOnlySequence<byte> payload = context.PayloadAsReadOnlySequence();
                var reader = new Utf8JsonReader(payload);
                return JsonSerializer.Deserialize<T>(ref reader, options)
                    ?? throw new RpcException(new Status(StatusCode.InvalidArgument, "Empty payload."));
            });
}
```

## 4. Unix Domain Sockets & Multi-Transport Hosting

Prefer Unix Domain Sockets (Linux/macOS) or Named Pipes (Windows) over
`localhost` TCP for same-host sidecar IPC. Place sockets in a private `0700`
directory (`chmod 0600` on the socket file), avoid world-writable `/tmp`,
declare `HttpProtocols.Http2` explicitly (no ALPN without TLS), and dispose the
`Socket` if `ConnectAsync` fails before handing ownership to `NetworkStream`.

```csharp
using System.Net.Sockets;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var socketPath = "/run/myapp/orders-grpc.sock";
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenUnixSocket(socketPath, listen =>
    {
        listen.Protocols = HttpProtocols.Http2;
    });
});

public static GrpcChannel CreateUdsChannel(string path)
{
    var handler = new SocketsHttpHandler
    {
        ConnectCallback = async (_, ct) =>
        {
            var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try
            {
                await socket.ConnectAsync(new UnixDomainSocketEndPoint(path), ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    };

    return GrpcChannel.ForAddress(
        "http://localhost",
        new GrpcChannelOptions { HttpHandler = handler, MaxReceiveMessageSize = 4 * 1024 * 1024 });
}
```

## 5. gRPC DoS & Hardening Diffs

| Risk | Bad Pattern | Hardened Pattern | Impact |
| --- | --- | --- | --- |
| Memory DoS | `MaxReceiveMessageSize = null` | Finite `1--4 MiB` cap + streaming | `[-]` -> `[+]` |
| Error leak | `EnableDetailedErrors = true` in Prod | `builder.Environment.IsDevelopment()` | `[-]` -> `[+]` |
| Schema leak | Anonymous `MapGrpcReflectionService()` in Prod | Gate behind `IsDevelopment()` or admin policy | `[-]` -> `[+]` |
| GC churn | `context.PayloadAsNewBuffer()` | `context.PayloadAsReadOnlySequence()` | `[ ]` -> `[+]` |
| Socket leak | Unwrapped `socket.ConnectAsync` in callback | `try/catch { socket.Dispose(); throw; }` | `[-]` -> `[+]` |
| CORS bypass | `AllowAnyOrigin()` + `DefaultEnabled = true` | Explicit origins + `.EnableGrpcWeb()` opt-in | `[-]` -> `[+]` |

```diff
- options.MaxReceiveMessageSize = null;
- options.EnableDetailedErrors = true;
- app.MapGrpcReflectionService();
+ options.MaxReceiveMessageSize = 1 * 1024 * 1024;
+ options.MaxSendMessageSize = 1 * 1024 * 1024;
+ options.EnableDetailedErrors = builder.Environment.IsDevelopment();
+ if (app.Environment.IsDevelopment()) app.MapGrpcReflectionService();
```

- [ ] `UseGrpcWeb` follows `UseRouting`/`UseCors` and opts in per service with exposed `Grpc-*` headers.
- [ ] `AddJsonTranscoding` preserves `[Authorize]` and request body caps.
- [ ] `MapGrpcReflectionService` is disabled or authenticated in Production.
- [ ] Custom marshallers use `GetBufferWriter` + `Complete` and `PayloadAsReadOnlySequence`.
- [ ] UDS listeners run in a private `0700` directory with explicit `HttpProtocols.Http2`.
