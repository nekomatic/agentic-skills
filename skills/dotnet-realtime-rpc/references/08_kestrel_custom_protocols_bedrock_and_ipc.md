# 08: Kestrel Custom Protocols, Bedrock, Nerdbank.Streams & IPC (.NET 8--10)

- **Side**: Server + Client (`S+C`)
- **Upstream Baseline**: `davidfowl/BedrockFramework` (`main @ 587e46d`, MIT), `AArnott/Nerdbank.Streams` (`main @ ad92bde`, MIT)

## Contents

- [1. Kestrel ConnectionHandler, TLS 1.2+ Floor & HTTP/3 QUIC](#1-kestrel-connectionhandler-tls-12-floor--http3-quic)
- [2. Bounded Length-Prefixed Framing (Bedrock IMessageReader/Writer)](#2-bounded-length-prefixed-framing-bedrock-imessagereaderwriter)
- [3. Hardened DnsCachingConnectionFactory](#3-hardened-dnscachingconnectionfactory)
- [4. Nerdbank.Streams MultiplexingStream & Composable Adapters](#4-nerdbankstreams-multiplexingstream--composable-adapters)
- [5. OS-Native IPC (UDS, Named Pipes, Shared Memory) & SerialPort Bridge](#5-os-native-ipc-uds-named-pipes-shared-memory--serialport-bridge)
- [6. TLS & Framing Hardening Diffs](#6-tls--framing-hardening-diffs)

## 1. Kestrel ConnectionHandler, TLS 1.2+ Floor & HTTP/3 QUIC

Use Kestrel `ConnectionHandler` for non-HTTP binary/text wire formats while
reusing Kestrel's managed socket loop, TLS, Named Pipes, and graceful shutdown.
Inspect `ITlsHandshakeFeature` inside `ListenOptions.Use(...)` before HTTP
parsing to enforce a TLS 1.2+ floor. Enable HTTP/3 (`HttpProtocols.Http1AndHttp2AndHttp3`)
on lossy edge links when `libmsquic` and UDP 443 are available.

```csharp
using System.IO.Pipelines;
using System.Net;
using System.Security.Authentication;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Connections.Features;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.Listen(IPAddress.Loopback, 5007, listen =>
    {
        listen.UseHttps();
        listen.Use(next => async ctx =>
        {
            var tls = ctx.Features.Get<ITlsHandshakeFeature>();
            if (tls is { Protocol: < SslProtocols.Tls12 })
            {
                ctx.Abort(new ConnectionAbortedException("TLS 1.2+ required."));
                return;
            }
            await next(ctx);
        });
        listen.UseConnectionHandler<EchoProtocolHandler>();
    });
});

internal sealed class EchoProtocolHandler : ConnectionHandler
{
    private const long MaxChunkBytes = 64 * 1024;

    public override async Task OnConnectedAsync(ConnectionContext connection)
    {
        var ct = connection.ConnectionClosed;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                ReadResult result = await connection.Transport.Input.ReadAsync(ct);
                var buffer = result.Buffer;
                if (buffer.Length > MaxChunkBytes)
                {
                    connection.Abort(new ConnectionAbortedException("Chunk limit exceeded."));
                    break;
                }
                foreach (var segment in buffer)
                {
                    await connection.Transport.Output.WriteAsync(segment, ct);
                }
                connection.Transport.Input.AdvanceTo(buffer.End);
                if (result.IsCompleted) break;
            }
        }
        finally
        {
            await connection.Transport.Input.CompleteAsync();
            await connection.Transport.Output.CompleteAsync();
        }
    }
}
```

## 2. Bounded Length-Prefixed Framing (Bedrock IMessageReader/Writer)

Validate `length >= 0 && length <= maxFrameBytes` **before** checking
`reader.Remaining < length` or calling `input.Slice(...)`. Set
`examined = input.End` when waiting for more bytes so `PipeReader` waits rather
than spinning.

```csharp
using System.Buffers;
using System.Buffers.Binary;
using System.IO;
using Bedrock.Framework.Protocols;

internal readonly record struct FrameMessage(ReadOnlySequence<byte> Payload);

internal sealed class BoundedLengthPrefixedProtocol(int maxFrameBytes = 1 * 1024 * 1024)
    : IMessageReader<FrameMessage>, IMessageWriter<FrameMessage>
{
    public bool TryParseMessage(
        in ReadOnlySequence<byte> input,
        ref SequencePosition consumed,
        ref SequencePosition examined,
        out FrameMessage message)
    {
        var reader = new SequenceReader<byte>(input);
        if (!reader.TryReadBigEndian(out int length))
        {
            message = default;
            return false;
        }

        if (length < 0 || length > maxFrameBytes)
            throw new InvalidDataException($"Frame length {length} outside 0..{maxFrameBytes}.");

        if (reader.Remaining < length)
        {
            examined = input.End;
            message = default;
            return false;
        }

        var payload = input.Slice(reader.Position, length);
        message = new FrameMessage(payload);
        consumed = payload.End;
        examined = consumed;
        return true;
    }

    public void WriteMessage(FrameMessage message, IBufferWriter<byte> output)
    {
        if (message.Payload.Length > maxFrameBytes)
            throw new InvalidOperationException("Outbound frame exceeds cap.");

        var header = output.GetSpan(4);
        BinaryPrimitives.WriteInt32BigEndian(header, checked((int)message.Payload.Length));
        output.Advance(4);

        foreach (var segment in message.Payload)
            output.Write(segment.Span);
    }
}
```

Process `result.Message.Payload` **before** calling `reader.Advance()` because
backing memory is reclaimed on advance.

## 3. Hardened DnsCachingConnectionFactory

Key cache entries by `host:port` (not host alone), forward `CancellationToken`
into `Dns.GetHostEntryAsync` and `ConnectAsync`, evict stale IPs immediately on
failure, bound `MemoryCacheOptions.SizeLimit`, and implement `IDisposable`.

```csharp
using System.Net;
using Microsoft.AspNetCore.Connections;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

internal sealed class SafeDnsCachingConnectionFactory(
    IConnectionFactory inner,
    TimeSpan ttl) : IConnectionFactory, IDisposable
{
    private readonly MemoryCache _cache = new(Options.Create(new MemoryCacheOptions
    {
        SizeLimit = 1024
    }));

    public async ValueTask<ConnectionContext> ConnectAsync(
        EndPoint endpoint,
        CancellationToken cancellationToken = default)
    {
        if (endpoint is not DnsEndPoint dns)
            return await inner.ConnectAsync(endpoint, cancellationToken);

        var cacheKey = $"{dns.Host}:{dns.Port}";
        if (_cache.TryGetValue(cacheKey, out IPEndPoint? cached) && cached is not null)
        {
            try { return await inner.ConnectAsync(cached, cancellationToken); }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                _cache.Remove(cacheKey);
            }
        }

        var entry = await Dns.GetHostEntryAsync(dns.Host, cancellationToken);
        foreach (var address in entry.AddressList)
        {
            var candidate = new IPEndPoint(address, dns.Port);
            try
            {
                var ctx = await inner.ConnectAsync(candidate, cancellationToken);
                _cache.Set(cacheKey, candidate, new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = ttl,
                    Size = 1
                });
                return ctx;
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested) { }
        }

        throw new InvalidOperationException($"Unable to connect to {dns.Host}:{dns.Port}.");
    }

    public void Dispose() => _cache.Dispose();
}
```

## 4. Nerdbank.Streams MultiplexingStream & Composable Adapters

Always authenticate and encrypt the outer transport before creating a
`MultiplexingStream` (v3), bound `DefaultChannelReceivingWindowSize`, and
allowlist accepted channel names.

```csharp
using System.Buffers.Binary;
using Nerdbank.Streams;

public static async Task RunMultiplexedServerAsync(Stream authenticatedStream, CancellationToken ct)
{
    var options = new MultiplexingStream.Options
    {
        ProtocolMajorVersion = 3,
        DefaultChannelReceivingWindowSize = 64 * 1024
    };
    await using var mx = await MultiplexingStream.CreateAsync(authenticatedStream, options, ct);
    mx.StartListening();

    string[] allowedChannels = ["control", "telemetry"];
    var tasks = allowedChannels.Select(async name =>
    {
        await using var ch = await mx.AcceptChannelAsync(name, ct);
        _ = ch.Input; // run framed protocol
    });
    await Task.WhenAll(tasks);
}

// Zero-copy length-prefix framing without intermediate MemoryStream:
public static void WriteLengthPrefixedFrame(IBufferWriter<byte> destination, ReadOnlySpan<byte> payload)
{
    var prefixing = new PrefixingBufferWriter<byte>(destination, expectedPrefixSize: 4);
    prefixing.Write(payload);
    Span<byte> header = stackalloc byte[4];
    BinaryPrimitives.WriteInt32BigEndian(header, checked((int)prefixing.Length));
    prefixing.Commit(header);
}
```

Additional composable adapters:
- **`FullDuplexStream.CreatePair()` / `.UsePipePair()`**: Deterministic
  in-memory duplex tests without opening TCP ports.
- **`MonitoringStream`**: Enforce hard read/write byte quotas and OTel counters
  (never log raw payload bytes).
- **`outer.ReadSlice(blobLength)` / `Substream`**: Isolate embedded blobs so
  nested parsers cannot over-read; always verify
  `blobLength >= 0 && blobLength <= maxBlobBytes` first and dispose before
  resuming reads on `outer`.
- **`SimplexStream`**: Bounded in-memory producer/consumer stream bridge.

## 5. OS-Native IPC (UDS, Named Pipes, Shared Memory) & SerialPort Bridge

Prefer OS-native IPC over unauthenticated `localhost` TCP ports:

- **Linux/macOS Unix Domain Sockets**: Place sockets in a `0700` private
  directory owned by the service user with `chmod 0600` on the socket file.
- **Windows Named Pipes**: Use `ListenNamedPipe` on Kestrel and apply
  restrictive `NamedPipeServerStreamAcl.Create` / `PipeSecurity` ACLs limiting
  access to the exact user/service SID.
- **`SharedMemoryDuplexPipe`**: Restrict memory-mapped region names and OS
  permissions strictly to trusted co-located processes.
- **`SerialPort.BaseStream` (RS-232/USB hardware)**: Not a native Kestrel
  transport. Run inside a `BackgroundService` with exclusive port ownership,
  reconnect backoff, a bounded `Channel<byte[]>`, command allowlists (no
  AT/shell injection), and TLS/auth on any exposed network surface.

## 6. TLS & Framing Hardening Diffs

| Risk | Anti-Pattern | Hardened Pattern | Impact |
| --- | --- | --- | --- |
| Frame DoS | `TryReadBigEndian(out int len) \|\| Remaining < len` | Check `0 <= len <= maxFrameBytes` first | `[-]` -> `[+]` |
| MITM | `AllowAnyRemoteCertificate()` | Standard CA trust store or pinned CA | `[-]` -> `[+]` |
| Weak secret | Hardcoded PFX password (`"testcert"`) | Secret store / `X509CertificateLoader` | `[-]` -> `[+]` |
| Unauth mux | Accepting arbitrary `MultiplexingStream` names | TLS/mTLS + channel allowlist | `[-]` -> `[+]` |
| Stale DNS | Caching by host only, ignoring CT/eviction | `host:port` key, CT, failure eviction, `SizeLimit` | `[ ]` -> `[+]` |

```diff
- if (!reader.TryReadBigEndian(out int len) || reader.Remaining < len) return false;
- clientBuilder.UseClientTls(o => o.AllowAnyRemoteCertificate());
+ if (!reader.TryReadBigEndian(out int len)) return false;
+ if (len < 0 || len > MaxFrameBytes)
+     throw new InvalidDataException($"Invalid frame length: {len}");
+ if (reader.Remaining < len) { examined = input.End; return false; }
```

- [ ] `length >= 0 && length <= maxFrameBytes` validated before slicing in every binary reader.
- [ ] Zero `AllowAnyRemoteCertificate` or hardcoded `"testcert"` passwords remain.
- [ ] `ConnectionContext.Transport.Input` and `Output` complete in `finally`.
- [ ] `MultiplexingStream` runs only over authenticated/encrypted streams with allowlisted channel names.
- [ ] `ReadSlice` validates length bounds and is disposed before continuing on outer stream.
- [ ] OS ACLs protect Named Pipes, UDS sockets, and shared memory IPC channels.
