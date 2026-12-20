# 10: SuperSocket TCP Servers, EasyClient & MCP Transports (.NET 8--10)

- **Side**: Server + Client (`S+C`)
- **Upstream Baseline**: `kerryjiang/SuperSocket` (`master @ 58406a9`, Apache-2.0)

## Contents

- [1. Host Builder & ASP.NET Core Co-Hosting](#1-host-builder--aspnet-core-co-hosting)
- [2. Terminator & CommandLine Pipeline Filters](#2-terminator--commandline-pipeline-filters)
- [3. FixedHeader Binary Framing & Overflow Guard](#3-fixedheader-binary-framing--overflow-guard)
- [4. Switching Pipeline Filters (Multi-Protocol Listeners)](#4-switching-pipeline-filters-multi-protocol-listeners)
- [5. EasyClient TCP Framing & LiveChat RoomService](#5-easyclient-tcp-framing--livechat-roomservice)
- [6. SuperSocket.MCP (stdio, HTTP & WebSocket)](#6-supersocketmcp-stdio-http--websocket)
- [7. Anti-Patterns & Bounds Hardening Diffs](#7-anti-patterns--bounds-hardening-diffs)

## 1. Host Builder & ASP.NET Core Co-Hosting

Use `AsSuperSocketHostBuilder` to co-host custom TCP/TLS socket servers inside
the same ASP.NET Core host as health probes and metrics. Always set
`options.MaxPackageLength`, configure TLS 1.2/1.3 on exposed listeners, bind
IPs/ports from configuration, and protect HTTP management/session APIs with
`.RequireAuthorization(...)`.

```csharp
using System.Security.Authentication;
using System.Text;
using SuperSocket.ProtoBase;
using SuperSocket.Server;
using SuperSocket.Server.Abstractions;
using SuperSocket.Server.Abstractions.Session;
using SuperSocket.Server.Host;

var builder = WebApplication.CreateBuilder(args);
builder.Host.AsSuperSocketHostBuilder<TextPackageInfo, LinePipelineFilter>()
    .UsePackageHandler(async (IAppSession session, TextPackageInfo package) =>
    {
        await session.SendAsync(Encoding.UTF8.GetBytes($"ECHO: {package.Text}\r\n"));
    })
    .ConfigureSuperSocket(options =>
    {
        options.Name = "DeviceGateway";
        options.MaxPackageLength = 64 * 1024;
        options.Listeners =
        [
            new ListenOptions
            {
                Ip = "127.0.0.1",
                Port = 4040,
                Security = SslProtocols.Tls12 | SslProtocols.Tls13
            }
        ];
    });

var app = builder.Build();
app.MapGet("/healthz", () => Results.Ok("ok"));
app.MapGet("/api/sessions", (IServerInfo server) => Results.Ok(new { server.SessionCount }))
    .RequireAuthorization("ops.read");
app.Run();
```

## 2. Terminator & CommandLine Pipeline Filters

Keep `MaxPackageLength` tight (e.g., `4 KiB`) for text command protocols.
Validate parameter counts, use `TryParse`, guard arithmetic with `checked`,
and never expose remote process-control commands like `Environment.Exit(0)`.

```csharp
using System.Text;
using SuperSocket.Command;
using SuperSocket.ProtoBase;
using SuperSocket.Server.Abstractions.Session;

internal sealed class ADD : IAsyncCommand<StringPackageInfo>
{
    public async ValueTask ExecuteAsync(IAppSession session, StringPackageInfo package, CancellationToken ct)
    {
        if (package.Parameters is null || package.Parameters.Length != 2)
        {
            await session.SendAsync(Encoding.UTF8.GetBytes("ERR expected 2 operands\r\n"), ct);
            return;
        }
        if (!long.TryParse(package.Parameters[0], out var a) ||
            !long.TryParse(package.Parameters[1], out var b))
        {
            await session.SendAsync(Encoding.UTF8.GetBytes("ERR invalid integer\r\n"), ct);
            return;
        }
        var result = checked(a + b);
        await session.SendAsync(Encoding.UTF8.GetBytes($"{result}\r\n"), ct);
    }
}
```

## 3. FixedHeader Binary Framing & Overflow Guard

Upstream `FixedHeaderPipelineFilter.cs` (L69) computes
`_totalSize = _headerSize + bodyLength;` without `checked`. Always validate
`bodyLength >= 0 && bodyLength <= MaxBodyBytes` **and** evaluate
`checked(HeaderSize + bodyLength)` inside `GetBodyLengthFromHeader`. Keep
`options.MaxPackageLength >= HeaderSize + MaxBodyBytes`.

```csharp
using System.Buffers;
using SuperSocket.ProtoBase;

internal sealed record BinaryFramePackage(byte Version, byte MessageType, ReadOnlyMemory<byte> Body);

internal sealed class SafeBinaryFrameFilter : FixedHeaderPipelineFilter<BinaryFramePackage>
{
    private const int HeaderSize = 6; // [version:1][type:1][length:4 BE]
    private const int MaxBodyBytes = 64 * 1024;

    public SafeBinaryFrameFilter() : base(HeaderSize) { }

    protected override int GetBodyLengthFromHeader(ref ReadOnlySequence<byte> buffer)
    {
        var reader = new SequenceReader<byte>(buffer);
        reader.Advance(2);
        if (!reader.TryReadBigEndian(out int bodyLength))
            throw new ProtocolException("Header length could not be read.");
        if (bodyLength < 0 || bodyLength > MaxBodyBytes)
            throw new ProtocolException($"Body length {bodyLength} outside 0..{MaxBodyBytes}.");

        _ = checked(HeaderSize + bodyLength);
        return bodyLength;
    }

    protected override BinaryFramePackage DecodePackage(ref ReadOnlySequence<byte> buffer)
    {
        var reader = new SequenceReader<byte>(buffer);
        reader.TryRead(out byte version);
        reader.TryRead(out byte messageType);
        reader.Advance(4);

        var bodySeq = buffer.Slice(reader.Position);
        ReadOnlyMemory<byte> body = bodySeq.IsSingleSegment ? bodySeq.First : bodySeq.ToArray();
        return new BinaryFramePackage(version, messageType, body);
    }
}
```

## 4. Switching Pipeline Filters (Multi-Protocol Listeners)

When one port serves multiple framing formats distinguished by a magic byte,
fail fast with `ProtocolException` on unrecognized prefixes and call
`reader.Rewind(1)` so the child filter still sees the leading byte.

```csharp
using System.Buffers;
using SuperSocket.ProtoBase;

internal sealed class MultiProtocolSwitchFilter : PipelineFilterBase<TextPackageInfo>
{
    private const byte PrefixA = (byte)'Y';
    private const byte PrefixB = (byte)'*';
    private readonly IPipelineFilter<TextPackageInfo> _filterA;
    private readonly IPipelineFilter<TextPackageInfo> _filterB;

    public MultiProtocolSwitchFilter()
    {
        _filterA = new FrameFilterA(this);
        _filterB = new FrameFilterB(this);
    }

    public override TextPackageInfo? Filter(ref SequenceReader<byte> reader)
    {
        if (!reader.TryRead(out byte flag))
            throw new ProtocolException("Protocol prefix byte missing.");

        NextFilter = flag switch
        {
            PrefixA => _filterA,
            PrefixB => _filterB,
            _ => throw new ProtocolException($"Unsupported protocol prefix: 0x{flag:X2}.")
        };

        reader.Rewind(1);
        return null;
    }
}

file sealed class FrameFilterA(IPipelineFilter<TextPackageInfo> returnFilter)
    : TerminatorPipelineFilter<TextPackageInfo>(new[] { (byte)'\n' })
{
    public override void Reset() { base.Reset(); NextFilter = returnFilter; }
}

file sealed class FrameFilterB(IPipelineFilter<TextPackageInfo> returnFilter)
    : TerminatorPipelineFilter<TextPackageInfo>(new[] { (byte)';' })
{
    public override void Reset() { base.Reset(); NextFilter = returnFilter; }
}
```

## 5. EasyClient TCP Framing & LiveChat RoomService

Reuse the shared `IPipelineFilter<T>` on `EasyClient<T>`, set
`MaxPackageLength`, check the `bool` returned by `ConnectAsync`, treat
`ReceiveAsync() is null` as clean EOF, and call `CloseAsync()` in `finally`:

```csharp
var client = new EasyClient<TextPackageInfo>(new LinePipelineFilter())
{
    MaxPackageLength = 64 * 1024
};
try
{
    if (!await client.ConnectAsync(endpoint, ct))
        throw new IOException("Failed to connect to TCP server.");

    await client.SendAsync(Encoding.UTF8.GetBytes("PING\r\n"));
    while (!ct.IsCancellationRequested)
    {
        var package = await client.ReceiveAsync();
        if (package is null) break;
        Console.WriteLine($"RX: {package.Text}");
    }
}
finally { await client.CloseAsync(); }
```

For stateful room fan-out (`LiveChat` pattern), store sessions in nested
`ConcurrentDictionary<string, ConcurrentDictionary<string, ChatSession>>`, remove
empty rooms with the atomic `KeyValuePair` `TryRemove` overload, invoke `Leave`
from `UseSessionHandler(onClosed: ...)`, pre-encode broadcast payloads once,
and isolate per-session `SendAsync` exceptions.

## 6. SuperSocket.MCP (stdio, HTTP & WebSocket)

Register `McpServer` and `IMcpToolHandler` implementations once as singletons
in DI (never instantiate `new McpServer(...)` per incoming packet). Validate all
tool arguments (`maxLength`, numeric ranges, canonical path containment), cap
`MaxPackageLength` (e.g., `256 KiB`), and bind network MCP listeners to
loopback or require TLS + authentication.

```csharp
internal sealed class SafeEchoToolHandler : IMcpToolHandler
{
    public Task<McpTool> GetToolDefinitionAsync() => Task.FromResult(new McpTool
    {
        Name = "echo",
        Description = "Echoes a bounded text message.",
        InputSchema = new
        {
            type = "object",
            properties = new { message = new { type = "string", maxLength = 512 } },
            required = new[] { "message" }
        }
    });

    public Task<McpToolResult> ExecuteAsync(Dictionary<string, object> arguments)
    {
        var text = arguments.TryGetValue("message", out var raw) ? raw?.ToString() ?? "" : "";
        if (text.Length > 512)
            throw new ArgumentException("Message exceeds 512 characters.");

        return Task.FromResult(new McpToolResult
        {
            Content = [new McpContent { Type = "text", Text = text }]
        });
    }
}
```

## 7. Anti-Patterns & Bounds Hardening Diffs

| Risk | Anti-Pattern | Hardened Pattern | Impact |
| --- | --- | --- | --- |
| Integer overflow | Unchecked `_headerSize + bodyLength` (L69) | `0 <= bodyLength <= MaxBodyBytes` + `checked` | `[-]` -> `[+]` |
| Remote kill | `QUIT` command calls `Environment.Exit(0)` | `await session.CloseAsync(CloseReason.LocalClosing)` | `[-]` -> `[+]` |
| Exposure | Plaintext Telnet / `/api/session` on `Ip = "Any"` | TLS + loopback/auth + `.RequireAuthorization` | `[-]` -> `[+]` |
| Memory DoS | Unbounded `MaxPackageLength` | Explicit tight cap on server and `EasyClient` | `[-]` -> `[+]` |
| Per-msg alloc | `new McpServer(...)` inside package callback | Singleton DI registration | `[ ]` -> `[+]` |

```diff
- if (cmd == "quit") { Environment.Exit(0); }
+ if (cmd == "quit") { await session.CloseAsync(CloseReason.LocalClosing); }
```

- [ ] `GetBodyLengthFromHeader` validates `>= 0`, `<= MaxBodyBytes`, and `checked(HeaderSize + bodyLength)`.
- [ ] Zero `Environment.Exit` calls exist in remote command handlers.
- [ ] `options.MaxPackageLength` is set on both server and `EasyClient<T>`.
- [ ] Co-hosted HTTP admin APIs require authorization; exposed listeners require TLS.
- [ ] `McpServer` is DI-registered as a singleton and validates all tool handler arguments.
