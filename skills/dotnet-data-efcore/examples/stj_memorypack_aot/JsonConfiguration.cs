using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace Example.Data.StjMemoryPackAot;

internal static class JsonDefaults
{
    public static void ConfigureSharedJson(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.PropertyNameCaseInsensitive = false;
#if NET10_0_OR_GREATER
        options.AllowDuplicateProperties = false;
#endif
        options.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        options.MaxDepth = 32;
        options.Converters.Add(new VogenTypesFactory());
        options.TypeInfoResolverChain.Insert(0, AppJsonContext.Default);
    }

    public static IServiceCollection AddAlignedJsonOptions(this IServiceCollection services)
    {
        services.ConfigureHttpJsonOptions(o => ConfigureSharedJson(o.SerializerOptions));
        services.AddControllers().AddJsonOptions(o => ConfigureSharedJson(o.JsonSerializerOptions));
        return services;
    }
}

internal sealed class BoundedTrimmedStringConverter(int maxChars) : JsonConverter<string>
{
    public override string Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException("Expected JSON string token.");

        var raw = reader.HasValueSequence
            ? Encoding.UTF8.GetString(reader.ValueSequence)
            : Encoding.UTF8.GetString(reader.ValueSpan);

        var trimmed = raw.Trim();
        if (trimmed.Length > maxChars)
            throw new JsonException($"String exceeds max length {maxChars}.");

        return trimmed;
    }

    public override void Write(
        Utf8JsonWriter writer,
        string value,
        JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}

internal static class HealthJsonWriter
{
    private static readonly JsonEncodedText StatusKey = JsonEncodedText.Encode("status");
    private static readonly JsonEncodedText HealthyVal = JsonEncodedText.Encode("healthy");

    public static void WriteHealthy(IBufferWriter<byte> output)
    {
        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteString(StatusKey, HealthyVal);
        writer.WriteEndObject();
    }
}
