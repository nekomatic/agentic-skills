// Original .NET 8--10 MIT illustration.
// Kestrel local IPC (Unix socket / Named Pipe) + TLS 1.2+ ConnectionHandler with bounded echo.

using System.IO.Pipelines;
using System.Net;
using System.Security.Authentication;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Connections.Features;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Logging;

namespace Example.Realtime.Ipc;

internal static class KestrelIpcHost
{
    public static void ConfigureListeners(
        IWebHostBuilder webHost,
        string? unixSocketPath,
        string? namedPipeName)
    {
        webHost.ConfigureKestrel(kestrel =>
        {
            if (!string.IsNullOrWhiteSpace(unixSocketPath))
            {
                // Place unixSocketPath inside a private 0700 directory with chmod 0600 on the socket.
                kestrel.ListenUnixSocket(unixSocketPath, listen =>
                {
                    listen.Protocols = HttpProtocols.Http2;
                });
            }

            if (!string.IsNullOrWhiteSpace(namedPipeName))
            {
                // Apply restrictive PipeSecurity ACLs on Windows deployments.
                kestrel.ListenNamedPipe(namedPipeName, listen =>
                {
                    listen.Protocols = HttpProtocols.Http2;
                });
            }

            kestrel.Listen(IPAddress.Loopback, 5007, listen =>
            {
                listen.UseHttps();
                listen.Use(next => async ctx =>
                {
                    var tls = ctx.Features.Get<ITlsHandshakeFeature>();
                    if (tls is { Protocol: < SslProtocols.Tls12 })
                    {
                        ctx.Abort(new ConnectionAbortedException("TLS 1.2 or higher is required."));
                        return;
                    }

                    await next(ctx);
                });
                listen.UseConnectionHandler<EchoProtocolHandler>();
            });
        });
    }
}

internal sealed class EchoProtocolHandler(ILogger<EchoProtocolHandler> logger) : ConnectionHandler
{
    private const long MaxChunkBytes = 64 * 1024;

    public override async Task OnConnectedAsync(ConnectionContext connection)
    {
        var ct = connection.ConnectionClosed;
        logger.LogInformation("Connection {ConnectionId} opened.", connection.ConnectionId);

        try
        {
            while (!ct.IsCancellationRequested)
            {
                ReadResult result = await connection.Transport.Input.ReadAsync(ct);
                var buffer = result.Buffer;

                if (buffer.Length > MaxChunkBytes)
                {
                    logger.LogWarning("Aborting {ConnectionId}: chunk cap exceeded.", connection.ConnectionId);
                    connection.Abort(new ConnectionAbortedException("Chunk limit exceeded."));
                    break;
                }

                if (!buffer.IsEmpty)
                {
                    foreach (var segment in buffer)
                    {
                        await connection.Transport.Output.WriteAsync(segment, ct);
                    }
                }

                connection.Transport.Input.AdvanceTo(buffer.End);
                if (result.IsCompleted)
                {
                    break;
                }
            }
        }
        finally
        {
            await connection.Transport.Input.CompleteAsync();
            await connection.Transport.Output.CompleteAsync();
            logger.LogInformation("Connection {ConnectionId} closed.", connection.ConnectionId);
        }
    }
}
