using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Serilog.Core;
using Serilog.Events;

internal sealed record CustomerPayload(string CustomerCode, string Email, string TaxId);

internal sealed class CustomerRedactionPolicy : IDestructuringPolicy
{
    public bool TryDestructure(
        object value,
        ILogEventPropertyValueFactory propertyValueFactory,
        [NotNullWhen(true)] out LogEventPropertyValue? result)
    {
        if (value is not CustomerPayload payload)
        {
            result = null;
            return false;
        }

        // Strict allowlist: PII fields are always masked even if new properties are added later.
        result = new StructureValue(
        [
            new LogEventProperty("CustomerCode", new ScalarValue(payload.CustomerCode)),
            new LogEventProperty("Email", new ScalarValue("[REDACTED]")),
            new LogEventProperty("TaxId", new ScalarValue("[REDACTED]"))
        ]);
        return true;
    }
}

internal sealed class TraceCorrelationEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        var activity = Activity.Current;
        if (activity is null)
        {
            return;
        }

        logEvent.AddPropertyIfAbsent(
            propertyFactory.CreateProperty("TraceId", activity.TraceId.ToString()));
        logEvent.AddPropertyIfAbsent(
            propertyFactory.CreateProperty("SpanId", activity.SpanId.ToString()));
    }
}
