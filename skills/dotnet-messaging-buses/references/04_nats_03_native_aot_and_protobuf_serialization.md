# NATS .NET Native AOT & Protobuf Serialization

## Contents

- [When to Apply](#when-to-apply)
- [1. Native AOT DI Registration with JsonSerializerContext](#1-native-aot-di-registration-with-jsonserializercontext)
- [2. Custom Protobuf INatsSerializer & Registry](#2-custom-protobuf-inatsserializer--registry)
- [3. Mixed JSON + Protobuf Serializer Registry](#3-mixed-json--protobuf-serializer-registry)
- [4. Hardening Diff: Reflection JSON under Native AOT](#4-hardening-diff-reflection-json-under-native-aot)
- [Checklist & Source Attribution](#checklist--source-attribution)

## When to Apply

Use this reference when publishing `.NET 8/9/10` Native AOT or trimmed containers with `nats.net.v2`, serializing high-throughput `Google.Protobuf` (`IMessage`) payloads, or combining multiple wire formats on a single `NatsConnection`.

## 1. Native AOT DI Registration with JsonSerializerContext

Use `AddNats` from `NATS.Client.Hosting` (NOT `AddNatsClient`, which wires reflection-based JSON by default) and supply `new NatsJsonContextSerializerRegistry(AppJsonContext.Default)`.

```csharp
using System.Text.Json.Serialization;
using NATS.Client.Core;
using NATS.Client.Hosting;

var builder = Host.CreateSlimApplicationBuilder(args);

builder.Services.AddNats(configureOpts: opts => opts with
{
    Url = builder.Configuration["Nats:Url"] ?? "nats://localhost:4222",
    SerializerRegistry = new NatsJsonContextSerializerRegistry(AppJsonContext.Default),
});

await builder.Build().RunAsync();

public sealed record SensorReading
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }
}

[JsonSerializable(typeof(SensorReading))]
internal partial class AppJsonContext : JsonSerializerContext;
```

## 2. Custom Protobuf INatsSerializer & Registry

Implement `INatsSerializer<T>` writing directly to `IBufferWriter<byte>` and parsing from `ReadOnlySequence<byte>` so Protobuf messages serialize with zero intermediate `byte[]` allocations.

```csharp
using System.Buffers;
using Google.Protobuf;
using NATS.Client.Core;

internal sealed class ProtoBufSerializer<T>(MessageParser<T> parser) : INatsSerializer<T>
    where T : class, IMessage<T>
{
    public void Serialize(IBufferWriter<byte> bufferWriter, T value)
    {
        value.WriteTo(bufferWriter);
    }

    public T? Deserialize(in ReadOnlySequence<byte> buffer)
    {
        return parser.ParseFrom(buffer);
    }

    public INatsSerializer<T> CombineWith(INatsSerializer<T> next) =>
        throw new NotSupportedException("Protobuf serializer is terminal.");
}

// Per-operation usage without replacing the connection-wide default registry
var greetingSerializer = new ProtoBufSerializer<Greeting>(Greeting.Parser);
await nats.PublishAsync("greetings.v1", new Greeting { Id = 42, Name = "Ada" }, serializer: greetingSerializer, cancellationToken: ct);
```

## 3. Mixed JSON + Protobuf Serializer Registry

Compose `NatsJsonContextSerializer<T>` with a fallback `INatsSerializer<T>` inside a custom `INatsSerializerRegistry` when one service exchanges both source-generated JSON DTOs and Protobuf contracts.

```csharp
using System.Buffers;
using Google.Protobuf;
using NATS.Client.Core;

internal sealed class MixedSerializerRegistry : INatsSerializerRegistry
{
    public INatsSerialize<T> GetSerializer<T>() =>
        new NatsJsonContextSerializer<T>(AppJsonContext.Default, FallbackProtoSerializer<T>.Default);

    public INatsDeserialize<T> GetDeserializer<T>() =>
        new NatsJsonContextSerializer<T>(AppJsonContext.Default, FallbackProtoSerializer<T>.Default);
}

internal sealed class FallbackProtoSerializer<T> : INatsSerializer<T>
{
    public static readonly INatsSerializer<T> Default = new FallbackProtoSerializer<T>();

    public void Serialize(IBufferWriter<byte> bufferWriter, T value)
    {
        if (value is IMessage message)
        {
            message.WriteTo(bufferWriter);
            return;
        }
        throw new NatsException($"No serializer registered for {typeof(T).Name}");
    }

    public T? Deserialize(in ReadOnlySequence<byte> buffer)
    {
        if (typeof(T) == typeof(Greeting))
        {
            return (T)(object)Greeting.Parser.ParseFrom(buffer);
        }
        throw new NatsException($"No deserializer registered for {typeof(T).Name}");
    }

    public INatsSerializer<T> CombineWith(INatsSerializer<T> next) => throw new NotSupportedException();
}
```

## 4. Hardening Diff: Reflection JSON under Native AOT

```csharp
// [-] BAD: AddNatsClient / NatsJsonSerializerRegistry.Default fails or throws under PublishAot=true
builder.Services.AddNatsClient();
// OR:
var opts = NatsOpts.Default with { SerializerRegistry = NatsJsonSerializerRegistry.Default };

// [+] GOOD: AOT-safe AddNats + source-generated NatsJsonContextSerializerRegistry
builder.Services.AddNats(configureOpts: opts => opts with
{
    SerializerRegistry = new NatsJsonContextSerializerRegistry(AppJsonContext.Default),
});
```

## Checklist & Source Attribution

- [+] Use `AddNats` (`NATS.Client.Hosting`) instead of `AddNatsClient` for `PublishAot=true` or trimmed single-file builds.
- [+] Add every published/subscribed JSON contract type as `[JsonSerializable(typeof(T))]` on your `JsonSerializerContext`.
- [+] Use `NatsBufferWriter<byte>` / `NatsMemoryOwner<byte>` with `NatsDefaultSerializerRegistry.Default` for raw binary frames.
- [+] Prefer per-call `serializer:` overrides when only one or two subjects use Protobuf.
- [+] Fail fast with a clear `NatsException` inside custom `INatsSerializer<T>` when an unregistered type is requested.
- **Upstream basis**: `nats-io/nats.net.v2` (`main @ 557f845`, Apache-2.0): `examples/Example.NativeAot/Program.cs`, `src/NATS.Extensions.Microsoft.DependencyInjection/NatsHostingExtensions.cs`, `src/NATS.Client.Hosting/NatsHostingExtensions.cs`.
