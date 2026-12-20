using Microsoft.Extensions.Compliance.Classification;
using Microsoft.Extensions.Compliance.Redaction;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static class PrivacyTaxonomy
{
    public static DataClassification Sensitive { get; } = new("Orders", "Sensitive");
    public static DataClassification Pseudonymous { get; } = new("Orders", "Pseudonymous");
}

internal sealed class SensitiveDataAttribute()
    : DataClassificationAttribute(PrivacyTaxonomy.Sensitive);

internal sealed class PseudonymousDataAttribute()
    : DataClassificationAttribute(PrivacyTaxonomy.Pseudonymous);

internal static class RedactionServiceExtensions
{
    public static IServiceCollection AddHardenedTelemetryLogging(
        this IServiceCollection services,
        IConfiguration configuration,
        ILoggingBuilder logging)
    {
        var keyId = configuration.GetValue<int>("Redaction:HmacKeyId");
        var hmacKey = configuration["Redaction:HmacKeyBase64"];
        if (string.IsNullOrWhiteSpace(hmacKey) || hmacKey.Length < 44)
        {
            throw new InvalidOperationException(
                "Redaction:HmacKeyBase64 must be loaded from a secret store (>= 44 Base64 chars).");
        }

        services.AddRedaction(redaction =>
        {
            redaction.SetFallbackRedactor<ErasingRedactor>();
            redaction.SetRedactor<ErasingRedactor>(
                new DataClassificationSet(PrivacyTaxonomy.Sensitive));
            redaction.SetRedactor<HmacRedactor>(
                options =>
                {
                    options.KeyId = keyId;
                    options.Key = hmacKey;
                },
                new DataClassificationSet(PrivacyTaxonomy.Pseudonymous));
        });

        logging.EnableRedaction();

        services.AddExtendedHttpClientLogging(options =>
        {
            options.LogBody = false;
            options.RequestHeadersDataClasses.Add("Authorization", PrivacyTaxonomy.Sensitive);
            options.RequestHeadersDataClasses.Add("Cookie", PrivacyTaxonomy.Sensitive);
        });

        return services;
    }
}
