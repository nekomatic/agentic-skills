# 09: MagicOnion Unary RPC, StreamingHub & MemoryPack (.NET 8--10)

- **Side**: Server + Client (`S+C`)
- **Upstream Baseline**: `Cysharp/MagicOnion` (`main @ 37a5515`, MIT)

## Contents

- [1. Unary IService & Code-Generated Clients](#1-unary-iservice--code-generated-clients)
- [2. StreamingHub Duplex & Group Broadcasting](#2-streaminghub-duplex--group-broadcasting)
- [3. JWT Auth, Client Filters & Server/Hub Filters](#3-jwt-auth-client-filters--serverhub-filters)
- [4. MemoryPack & Bounded Custom Serializer Provider](#4-memorypack--bounded-custom-serializer-provider)
- [5. JSON Transcoding, Raw gRPC Co-Hosting, AOT & Metrics](#5-json-transcoding-raw-grpc-co-hosting-aot--metrics)
- [6. MagicOnion Anti-Patterns & Security Diffs](#6-magiconion-anti-patterns--security-diffs)

## 1. Unary IService & Code-Generated Clients

Use `IService<T>` for stateless C#-to-C# RPC sharing a lightweight contracts
assembly without maintaining `.proto` files. Always declare
`[MagicOnionClientGeneration(...)]` in client assemblies so trimmed and Native
AOT builds avoid runtime IL emit. (Unity client scripts are outside this
server/C# scope.)

```csharp
using Grpc.Core;
using Grpc.Net.Client;
using MagicOnion;
using MagicOnion.Client;
using MagicOnion.Server;

public interface IGreetingService : IService<IGreetingService>
{
    UnaryResult<string> SayHelloAsync(string name);
}

internal sealed class GreetingService : ServiceBase<IGreetingService>, IGreetingService
{
    public UnaryResult<string> SayHelloAsync(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ReturnStatusException(StatusCode.InvalidArgument, "Name is required.");

        return UnaryResult.FromResult($"Hello, {name}!");
    }
}

[MagicOnionClientGeneration(typeof(IGreetingService))]
partial class MagicOnionClientInitializer { }

public static async Task<string> CallGreetingAsync(GrpcChannel channel, string name, CancellationToken ct)
{
    var client = MagicOnionClient.Create<IGreetingService>(channel)
        .WithCancellationToken(ct)
        .WithDeadline(DateTime.UtcNow.AddSeconds(5));
    return await client.SayHelloAsync(name);
}
```

## 2. StreamingHub Duplex & Group Broadcasting

Use `IStreamingHub<TSelf, TReceiver>` for stateful bidirectional messaging with
room/group broadcasts. Guard joined-room preconditions explicitly, bound room
names and message sizes, remove connections in `OnDisconnected`, and always
call `await hub.DisposeAsync()` on clients.

```csharp
using Grpc.Core;
using Grpc.Net.Client;
using MagicOnion;
using MagicOnion.Client;
using MagicOnion.Server.Hubs;

public interface IRoomHubReceiver
{
    void OnMessage(string user, string text);
}

public interface IRoomHub : IStreamingHub<IRoomHub, IRoomHubReceiver>
{
    ValueTask JoinAsync(string roomName, string userName);
    ValueTask SendAsync(string text);
    ValueTask LeaveAsync();
}

internal sealed class RoomHub : StreamingHubBase<IRoomHub, IRoomHubReceiver>, IRoomHub
{
    private IGroup<IRoomHubReceiver>? _room;
    private string _userName = string.Empty;

    public async ValueTask JoinAsync(string roomName, string userName)
    {
        if (string.IsNullOrWhiteSpace(roomName) || roomName.Length > 64)
            throw new ReturnStatusException(StatusCode.InvalidArgument, "Invalid room name.");

        _userName = userName;
        _room = await Group.AddAsync(roomName);
    }

    public ValueTask SendAsync(string text)
    {
        if (_room is null)
            throw new ReturnStatusException(StatusCode.FailedPrecondition, "Join a room first.");
        if (string.IsNullOrWhiteSpace(text) || text.Length > 2048)
            throw new ReturnStatusException(StatusCode.InvalidArgument, "Invalid message length.");

        _room.All.OnMessage(_userName, text);
        return ValueTask.CompletedTask;
    }

    public async ValueTask LeaveAsync()
    {
        if (_room is not null)
        {
            await _room.RemoveAsync(Context);
            _room = null;
        }
    }

    protected override ValueTask OnDisconnected() => LeaveAsync();
}
```

## 3. JWT Auth, Client Filters & Server/Hub Filters

Run `UseAuthentication()` and `UseAuthorization()` before
`MapMagicOnionService()`. Enforce `RequireHttpsMetadata = true` and fetch
fresh bearer tokens inside an `IClientFilter`. Register DI-dependent server and
hub filters via `options.GlobalFilters.Add<T>()` and
`options.GlobalStreamingHubFilters.Add<T>()`, ordering auth/rate-limit filters
ahead of logging filters.

```csharp
using System.Diagnostics;
using Grpc.Core;
using MagicOnion.Client;
using MagicOnion.Server;
using MagicOnion.Server.Hubs;
using Microsoft.Extensions.Logging;

internal sealed class BearerTokenClientFilter(Func<CancellationToken, ValueTask<string>> tokenProvider)
    : IClientFilter
{
    public async ValueTask<ResponseContext> SendAsync(
        RequestContext context,
        Func<RequestContext, ValueTask<ResponseContext>> next)
    {
        var token = await tokenProvider(context.CallOptions.CancellationToken);
        var headers = context.CallOptions.Headers ?? new Metadata();
        headers.Add("authorization", $"Bearer {token}");
        return await next(context.WithCallOptions(context.CallOptions.WithHeaders(headers)));
    }
}

internal sealed class TimingFilter(ILogger<TimingFilter> logger) : MagicOnionFilterAttribute
{
    public override async ValueTask Invoke(ServiceContext context, Func<ServiceContext, ValueTask> next)
    {
        var start = Stopwatch.GetTimestamp();
        try
        {
            await next(context);
        }
        catch (ReturnStatusException) { throw; }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled error in {Method}", context.CallContext.Method);
            throw new ReturnStatusException(StatusCode.Internal, "Request could not be completed.");
        }
        finally
        {
            logger.LogInformation(
                "MagicOnion {Path} completed in {ElapsedMs:F1}ms",
                context.CallContext.Method, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
    }
}

internal sealed class HubAuditFilter(ILogger<HubAuditFilter> logger) : StreamingHubFilterAttribute
{
    public override async ValueTask Invoke(StreamingHubContext context, Func<StreamingHubContext, ValueTask> next)
    {
        logger.LogInformation("Hub call {Path} from {Peer}", context.Path, context.ServiceContext.CallContext.Peer);
        await next(context);
    }
}
```

## 4. MemoryPack & Bounded Custom Serializer Provider

Match serializer providers (`MemoryPack` vs default `MessagePack`) identically
across server and every client. Wrap custom providers to enforce byte caps.

```csharp
using System.Buffers;
using System.Reflection;
using MagicOnion.Serialization;
using MagicOnion.Serialization.MemoryPack;
using MemoryPack;

[MemoryPackable]
public partial record OrderSnapshot(string OrderId, long TotalCents);

internal sealed class BoundedSerializerProvider(
    IMagicOnionSerializerProvider inner,
    int maxPayloadBytes) : IMagicOnionSerializerProvider
{
    public IMagicOnionSerializer Create(MethodType methodType, MethodInfo? methodInfo) =>
        new BoundedSerializer(inner.Create(methodType, methodInfo), maxPayloadBytes);

    private sealed class BoundedSerializer(IMagicOnionSerializer inner, int maxBytes) : IMagicOnionSerializer
    {
        public T? Deserialize<T>(in ReadOnlySequence<byte> bytes)
        {
            if (bytes.Length > maxBytes)
                throw new InvalidOperationException("Payload exceeds serializer cap.");
            return inner.Deserialize<T>(in bytes);
        }

        public void Serialize<T>(IBufferWriter<byte> writer, in T? value) =>
            inner.Serialize(writer, in value);
    }
}
```

Prefer TLS (`https://`) for transport confidentiality over ad-hoc custom
payload encryption.

## 5. JSON Transcoding, Raw gRPC Co-Hosting, AOT & Metrics

Co-host raw `.proto` gRPC and MagicOnion services cleanly by calling both
`MapGrpcService<T>()` and `MapMagicOnionService()`. Remember `IStreamingHub`
duplex endpoints are not callable over plain REST JSON transcoding. Gate
`UseSwagger()` / `UseSwaggerUI()` strictly behind `IsDevelopment()` (or
internal auth policies) and inspect `MagicOnionJsonTranscodingMetadata` in
OpenAPI operation filters so Swagger reflects `[Authorize]`:

```csharp
using MagicOnion.Server.JsonTranscoding;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

internal sealed class MagicOnionAuthOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var requiresAuth = context.ApiDescription.ActionDescriptor.EndpointMetadata
            .OfType<MagicOnionJsonTranscodingMetadata>()
            .Any(m => m.Method.Metadata.Metadata.OfType<AuthorizeAttribute>().Any());
        if (!requiresAuth) return;

        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            }] = []
        });
    }
}
```

OpenTelemetry metrics subscription:

```csharp
builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics =>
    {
        metrics.AddMeter("MagicOnion.Server");
        metrics.AddAspNetCoreInstrumentation();
        metrics.AddOtlpExporter();
    });
```

## 6. MagicOnion Anti-Patterns & Security Diffs

| Risk | Anti-Pattern | Hardened Pattern | Impact |
| --- | --- | --- | --- |
| AOT failure | Missing `[MagicOnionClientGeneration]` | Partial initializer listing all interfaces | `[-]` -> `[+]` |
| Info leak | `ReturnStatusException(Internal, ex.ToString())` | Generic detail + structured server log | `[-]` -> `[+]` |
| Auth bypass | Prod Swagger UI or unprotected JSON transcoding | `[Authorize]` + `IsDevelopment()` gate | `[-]` -> `[+]` |
| Memory leak | Missing `hub.DisposeAsync()` or `OnDisconnected` | `finally { await hub.DisposeAsync(); }` + remove | `[ ]` -> `[+]` |
| Deser mismatch | Server `MemoryPack` / client `MessagePack` | Shared serializer provider constant | `[ ]` -> `[+]` |

- [ ] Every client assembly includes `[MagicOnionClientGeneration]` and verifies zero `IL2026`/`IL3050` warnings.
- [ ] `UseAuthentication` and `UseAuthorization` run before `MapMagicOnionService`.
- [ ] `MessageSerializer` matches identically across server and all clients.
- [ ] `UseSwagger` / `UseSwaggerUI` are disabled in Production; `ReturnStatusException` hides internals.
- [ ] All `IStreamingHub` methods enforce size limits, room-joined preconditions, and `OnDisconnected` cleanup.
