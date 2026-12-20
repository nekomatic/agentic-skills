using Microsoft.Extensions.Logging;

internal sealed record OrderLogPayload(
    string OrderId,
    string Region,
    [property: PseudonymousData] string CustomerEmail,
    [property: SensitiveData] string PaymentToken);

internal static partial class OrderLogMessages
{
    [LoggerMessage(
        EventId = 1001,
        Level = LogLevel.Information,
        Message = "Order {OrderId} accepted in region {Region}")]
    public static partial void OrderAccepted(
        this ILogger logger,
        string orderId,
        string region);

    [LoggerMessage(
        EventId = 1002,
        Level = LogLevel.Information,
        Message = "Order snapshot recorded")]
    public static partial void OrderSnapshotRecorded(
        this ILogger logger,
        [LogProperties(OmitReferenceName = true)] OrderLogPayload payload);

    [LoggerMessage(
        EventId = 2001,
        Level = LogLevel.Error,
        Message = "Order {OrderId} processing failed")]
    public static partial void OrderFailed(
        this ILogger logger,
        string orderId,
        Exception exception);
}
