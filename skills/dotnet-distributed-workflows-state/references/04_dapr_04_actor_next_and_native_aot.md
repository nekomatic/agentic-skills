# 04. Actor.Next and Native AOT

## Contents

- [Context and Package Selection](#context-and-package-selection)
- [1. Native AOT Wire Serializer (JsonSerializerContext)](#1-native-aot-wire-serializer-jsonserializercontext)
- [2. Actor Definition, Typed State, and Timers](#2-actor-definition-typed-state-and-timers)
- [3. Host Wiring and Virtual-Time Unit Testing](#3-host-wiring-and-virtual-time-unit-testing)
- [4. State Schema Upcasting with IActorStateUpcaster](#4-state-schema-upcasting-with-iactorstateupcaster)
- [5. Bad-to-Good Hardening Diff](#5-bad-to-good-hardening-diff)
- [Checklist](#checklist)
- [Upstream Attribution](#upstream-attribution)

## Context and Package Selection

`Dapr.Actors.Next` (`Dapr.Actors.Next.Abstractions`, `Dapr.Actors.Next.Core`,
`Dapr.Actors.Next.SourceGenerators`, `Dapr.Actors.Next.Testing`) provides
Native AOT-ready actors, source-generated clients, explicit `IActorWireSerializer`,
chained `IActorStateUpcaster<TFrom, TTo>` migrations, and deterministic
virtual-time testing via `ActorTestRuntime`.

## 1. Native AOT Wire Serializer (JsonSerializerContext)

Register every state envelope, DTO, and nested collection type on a
`JsonSerializerContext` so serialization never falls back to runtime reflection.

```csharp
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapr.Actors.Next.Abstractions.State;
using Dapr.Actors.Next.Core.Serialization;
using Dapr.Common.Serialization;

internal sealed class AotBasketWireSerializer : IActorWireSerializer
{
    public byte[] JsonToBytes(string? json) =>
        string.IsNullOrEmpty(json) ? [] : Encoding.UTF8.GetBytes(json);

    public string? BytesToJson(ReadOnlyMemory<byte> bytes) =>
        bytes.IsEmpty ? null : Encoding.UTF8.GetString(bytes.Span);

    public byte[] SerializeToBytes<T>(T value) =>
        JsonSerializer.SerializeToUtf8Bytes(value, typeof(T), BasketJsonContext.Default);

    public T? DeserializeFromBytes<T>(ReadOnlyMemory<byte> bytes) =>
        bytes.IsEmpty ? default : (T?)JsonSerializer.Deserialize(bytes.Span, typeof(T), BasketJsonContext.Default);
}

internal sealed class AotBasketDaprSerializer : IDaprSerializer
{
    public string Serialize<T>(T value) =>
        JsonSerializer.Serialize(value, typeof(T), BasketJsonContext.Default);

    [RequiresUnreferencedCode("Runtime-type serialization is unsupported under AOT.")]
    [RequiresDynamicCode("Runtime-type serialization is unsupported under AOT.")]
    public string Serialize(object? value, Type? inputType = null) =>
        JsonSerializer.Serialize(value, inputType ?? value?.GetType() ?? typeof(object), BasketJsonContext.Default);

    public T? Deserialize<T>(string? data) =>
        string.IsNullOrEmpty(data) ? default : (T?)JsonSerializer.Deserialize(data, typeof(T), BasketJsonContext.Default);

    [RequiresUnreferencedCode("Runtime-type deserialization is unsupported under AOT.")]
    [RequiresDynamicCode("Runtime-type deserialization is unsupported under AOT.")]
    public object? Deserialize(string? data, Type returnType) =>
        string.IsNullOrEmpty(data) ? null : JsonSerializer.Deserialize(data, returnType, BasketJsonContext.Default);
}

[JsonSerializable(typeof(ActorStateEnvelope<BasketState>))]
[JsonSerializable(typeof(BasketState))]
[JsonSerializable(typeof(BasketItem))]
[JsonSerializable(typeof(Dictionary<string, int>))]
internal sealed partial class BasketJsonContext : JsonSerializerContext;
```

## 2. Actor Definition, Typed State, and Timers

```csharp
using Dapr.Actors.Next.Abstractions;
using Dapr.Actors.Next.Abstractions.Attributes;
using Dapr.Actors.Next.Abstractions.State;
using Dapr.Actors.Next.Core.Activation;
using Dapr.Actors.Next.Core.Timers;

[GenerateActorClient]
public interface IBasketActor : IActor
{
    Task AddAsync(BasketItem item, CancellationToken ct = default);
    Task ExpireAsync(CancellationToken ct = default);
}

public sealed record BasketItem(string Sku, int Quantity);

public sealed class BasketState
{
    public Dictionary<string, int> Items { get; set; } = [];
    public bool Expired { get; set; }
}

[DaprActor("Basket")]
public sealed class BasketActor(
    ActorActivationContext context,
    IActorTimerScheduler timers) : Actor, IBasketActor
{
    protected override ActorId Id => context.ActorId;
    protected override IActorStateAccessor State => context.State;

    public async Task AddAsync(BasketItem item, CancellationToken ct = default)
    {
        var slot = await State.GetOrCreateAsync("basket", static () => new BasketState(), ct);
        slot.Value.Items[item.Sku] = slot.Value.Items.GetValueOrDefault(item.Sku) + item.Quantity;
        slot.Value.Expired = false;
        await timers.RescheduleAsync("Basket", Id, "expire", TimeSpan.FromMinutes(20), nameof(ExpireAsync), string.Empty, cancellationToken: ct);
    }

    public async Task ExpireAsync(CancellationToken ct = default)
    {
        var slot = await State.GetOrCreateAsync("basket", static () => new BasketState(), ct);
        slot.Value.Expired = true;
    }
}
```

## 3. Host Wiring and Virtual-Time Unit Testing

```csharp
using Dapr.Actors.Next.Abstractions;
using Dapr.Actors.Next.Core.Client;
using Dapr.Actors.Next.Core.Serialization;
using Dapr.Actors.Next.Testing;
using Dapr.Common.Serialization;
using Microsoft.Extensions.DependencyInjection;

// Host registration:
// builder.Services.AddSingleton<IDaprSerializer, AotBasketDaprSerializer>();
// builder.Services.AddSingleton<IActorWireSerializer, AotBasketWireSerializer>();
// builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, BasketJsonContext.Default));
// builder.Services.AddDaprActors();
// Endpoint call: proxies.Create<IBasketActor>(ActorId.Create(id), "Basket").AddAsync(item, ct);

public static async Task VerifyTimerWithVirtualClockAsync()
{
    await using var runtime = new ActorTestRuntime(services => services.AddDaprActors(_ => { }));
    var basket = runtime.CreateActor<IBasketActor>(ActorId.Create("b-1"), "Basket");

    var add = basket.AddAsync(new BasketItem("sku-1", 1));
    await runtime.RunToIdle();
    await add;

    runtime.Time.Advance(TimeSpan.FromMinutes(20));
    await runtime.RunToIdle();
}
```

## 4. State Schema Upcasting with IActorStateUpcaster

```csharp
using Dapr.Actors.Next.Abstractions.State;

internal sealed record BasketStateV1(IReadOnlyList<string> Skus);
internal sealed record BasketStateV2(IReadOnlyDictionary<string, int> Counts);

internal sealed class BasketV1ToV2Upcaster : IActorStateUpcaster<BasketStateV1, BasketStateV2>
{
    public ValueTask<BasketStateV2> UpcastAsync(BasketStateV1 state, CancellationToken ct = default)
    {
        var counts = state.Skus.GroupBy(static s => s, StringComparer.Ordinal).ToDictionary(static g => g.Key, static g => g.Count());
        return ValueTask.FromResult(new BasketStateV2(counts));
    }
}
```

## 5. Bad-to-Good Hardening Diff

```csharp
// BAD: omits ActorStateEnvelope<T> from JsonSerializerContext (fails at runtime under Native AOT).
// [JsonSerializable(typeof(BasketState))]  <-- missing envelope type!

// GOOD: registers ActorStateEnvelope<BasketState> and wires both serializer interfaces in DI.
// [JsonSerializable(typeof(ActorStateEnvelope<BasketState>))]
// [JsonSerializable(typeof(BasketState))]
```

## Checklist

- [+] Include `ActorStateEnvelope<TState>` on the `JsonSerializerContext` for every persisted state type.
- [+] Register both `IDaprSerializer` and `IActorWireSerializer` and insert the context into `TypeInfoResolverChain`.
- [+] Use `ActorTestRuntime.Time.Advance(...)` and `RunToIdle` instead of `Task.Delay` in unit tests.
- [+] Chain `IActorStateUpcaster<TFrom, TTo>` implementations for backward-compatible state evolution and call `State.GraduateAsync<T>` only after all replicas run the new schema.

## Upstream Attribution

Patterns verified statically against `dapr/dotnet-sdk` (`master @ b1b4e5c`, Apache-2.0):
`examples/Actor.Next/01-Cart/AotCartWireSerializer.cs`,
`examples/Actor.Next/01-Cart/CartActor.cs`,
`examples/Actor.Next/01-Cart/Program.cs`,
`examples/Actor.Next/01-Cart/Cart.Next.Example01.Tests/CartActorTests.cs`,
`examples/Actor.Next/02-Migration/Upcasters.cs`, and
`examples/Actor.Next/02-Migration/CartActor.cs`.
