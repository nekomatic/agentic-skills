using System.Diagnostics;
using System.Diagnostics.Metrics;

internal sealed class OrderTelemetry : IDisposable
{
    public const string ServiceName = "Orders.Api";
    public const string SourceName = "Orders.Api.Domain";
    public const string MeterName = "Orders.Api.Metrics";

    public ActivitySource ActivitySource { get; } = new(SourceName, "1.0.0");
    public Meter Meter { get; } = new(MeterName, "1.0.0");
    public Counter<long> OrdersCreated { get; }

    public OrderTelemetry()
    {
        OrdersCreated = Meter.CreateCounter<long>(
            name: "orders.created",
            unit: "{order}",
            description: "Total orders accepted.");
    }

    public void RecordOrderCreated(string region, string tier)
    {
        OrdersCreated.Add(
            1,
            new KeyValuePair<string, object?>("region", region),
            new KeyValuePair<string, object?>("tier", tier));
    }

    public void Dispose()
    {
        ActivitySource.Dispose();
        Meter.Dispose();
    }
}
