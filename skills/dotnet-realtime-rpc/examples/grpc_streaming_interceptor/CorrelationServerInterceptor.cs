// Original .NET 8--10 MIT illustration.
// Structured gRPC server & client interceptors: correlation ID only, never raw headers or payloads.

using System.Diagnostics;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Microsoft.Extensions.Logging;

namespace Example.Realtime.Grpc;

internal sealed class CorrelationServerInterceptor(ILogger<CorrelationServerInterceptor> logger)
    : Interceptor
{
    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        var correlationId = ResolveCorrelationId(context);
        var start = Stopwatch.GetTimestamp();
        try
        {
            return await continuation(request, context);
        }
        catch (RpcException ex)
        {
            logger.LogWarning(
                "gRPC unary {Method} failed with {Status} (corr={CorrelationId})",
                context.Method, ex.StatusCode, correlationId);
            throw;
        }
        finally
        {
            logger.LogInformation(
                "gRPC unary {Method} finished in {ElapsedMs:F1}ms (corr={CorrelationId})",
                context.Method, Stopwatch.GetElapsedTime(start).TotalMilliseconds, correlationId);
        }
    }

    public override async Task DuplexStreamingServerHandler<TRequest, TResponse>(
        IAsyncStreamReader<TRequest> requestStream,
        IServerStreamWriter<TResponse> responseStream,
        ServerCallContext context,
        DuplexStreamingServerMethod<TRequest, TResponse> continuation)
    {
        var correlationId = ResolveCorrelationId(context);
        var start = Stopwatch.GetTimestamp();
        try
        {
            await continuation(requestStream, responseStream, context);
        }
        catch (RpcException ex)
        {
            logger.LogWarning(
                "gRPC duplex {Method} failed with {Status} (corr={CorrelationId})",
                context.Method, ex.StatusCode, correlationId);
            throw;
        }
        finally
        {
            logger.LogInformation(
                "gRPC duplex {Method} closed after {ElapsedMs:F1}ms (corr={CorrelationId})",
                context.Method, Stopwatch.GetElapsedTime(start).TotalMilliseconds, correlationId);
        }
    }

    private static string ResolveCorrelationId(ServerCallContext context) =>
        context.RequestHeaders.GetValue("x-correlation-id")
        ?? Activity.Current?.TraceId.ToString()
        ?? "none";
}

internal sealed class CorrelationClientInterceptor : Interceptor
{
    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
    {
        var headers = context.Options.Headers ?? new Metadata();
        if (headers.Get("x-correlation-id") is null)
        {
            headers.Add("x-correlation-id", Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N"));
        }

        var nextOptions = context.Options.WithHeaders(headers);
        var nextContext = new ClientInterceptorContext<TRequest, TResponse>(
            context.Method, context.Host, nextOptions);
        return continuation(request, nextContext);
    }
}
