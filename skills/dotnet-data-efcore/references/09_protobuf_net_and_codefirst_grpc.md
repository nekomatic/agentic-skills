# 09. protobuf-net & Code-First gRPC (.NET 8--10)

## Contents

- [Overview & When to Choose](#overview--when-to-choose)
- [Attribute-Based Contracts & Immutable Types](#attribute-based-contracts--immutable-types)
- [Schema Evolution Rules](#schema-evolution-rules)
- [Inheritance with `[ProtoInclude]`](#inheritance-with-protoinclude)
- [Code-First Configuration via `RuntimeTypeModel`](#code-first-configuration-via-runtimetypemodel)
- [Code-First gRPC (`protobuf-net.Grpc`)](#code-first-grpc-protobuf-netgrpc)
- [Serialization Format Comparison](#serialization-format-comparison)
- [Checklist](#checklist)

## Overview & When to Choose

`protobuf-net` (Apache-2.0) implements Google Protocol Buffers for `.NET` using
attribute-based or code-first configuration. Its wire format is compatible with
Java, Go, Python, and C++ protobuf implementations, making it well suited for
polyglot RPC and compact binary persistence where schemas evolve independently.

## Attribute-Based Contracts & Immutable Types

Annotate contracts with `[ProtoContract]` and stable unique `[ProtoMember(N)]`
field numbers. Use `SkipConstructor = true` with `required init` properties for
immutable DTOs and stream directly instead of allocating intermediate `byte[]`
buffers when writing to sockets or files.

```csharp
using ProtoBuf;

[ProtoContract]
internal enum OrderStatus
{
    Unspecified = 0, // Zero is protobuf default -- always name explicitly
    Confirmed = 1,
    Shipped = 2,
    Cancelled = 3
}

[ProtoContract(SkipConstructor = true)]
internal sealed record OrderItem
{
    [ProtoMember(1)] public required string ProductId { get; init; }
    [ProtoMember(2)] public required int Quantity { get; init; }
    [ProtoMember(3)] public required decimal UnitPrice { get; init; }
}

[ProtoContract(SkipConstructor = true)]
internal sealed record OrderMessage
{
    [ProtoMember(1)] public required int Id { get; init; }
    [ProtoMember(2)] public required string CustomerId { get; init; }
    [ProtoMember(3)] public required decimal TotalAmount { get; init; }
    [ProtoMember(4)] public required OrderStatus Status { get; init; }
    [ProtoMember(5)] public required IReadOnlyList<OrderItem> Items { get; init; }
}
```

Export `.proto` definitions for non-`.NET` consumers with
`Serializer.GetProto<OrderMessage>()`.

## Schema Evolution Rules

1. **Never reuse or renumber** a `[ProtoMember(N)]` tag after data has been
   serialized or published.
2. Start numbering at `1` and leave reserved gaps (e.g., `10..19`) for logically
   related future additions.
3. Add new optional fields with unused tags: older payloads decode with default
   values on new readers, and new fields are skipped cleanly by older readers.
4. Set enum value `0` to `Unspecified` or `Unknown` so absent enum fields are
   unambiguously distinguishable from real business states.

## Inheritance with `[ProtoInclude]`

Declare closed subtype tags directly on the base contract. Plan tag numbers
carefully because they are permanent wire identifiers.

```csharp
[ProtoContract]
[ProtoInclude(10, typeof(CardPayment))]
[ProtoInclude(11, typeof(BankPayment))]
internal abstract record Payment
{
    [ProtoMember(1)] public required string TransactionId { get; init; }
    [ProtoMember(2)] public required decimal Amount { get; init; }
}

[ProtoContract(SkipConstructor = true)]
internal sealed record CardPayment : Payment
{
    [ProtoMember(1)] public required string CardLast4 { get; init; }
}

[ProtoContract(SkipConstructor = true)]
internal sealed record BankPayment : Payment
{
    [ProtoMember(1)] public required string AccountLast4 { get; init; }
}
```

## Code-First Configuration via `RuntimeTypeModel`

When serializing external DTOs you cannot annotate directly, configure a model
once at startup (never per request):

```csharp
using ProtoBuf.Meta;

var model = RuntimeTypeModel.Create();
model.Add(typeof(ExternalProduct), applyDefaultBehaviour: false)
    .Add(1, nameof(ExternalProduct.Id))
    .Add(2, nameof(ExternalProduct.Name))
    .Add(3, nameof(ExternalProduct.Price));
model.CompileInPlace();
```

## Code-First gRPC (`protobuf-net.Grpc`)

Define C# service interfaces with `[ServiceContract]`/`[OperationContract]` and
pass `CallContext` to propagate `CancellationToken` and deadlines cleanly:

```csharp
using ProtoBuf.Grpc;
using ProtoBuf.Grpc.Configuration;
using System.ServiceModel;

[ServiceContract]
internal interface IOrderGrpcService
{
    [OperationContract]
    ValueTask<OrderReply> GetOrderAsync(OrderLookup request, CallContext context = default);
}

[ProtoContract(SkipConstructor = true)]
internal sealed record OrderLookup
{
    [ProtoMember(1)] public required int OrderId { get; init; }
}

[ProtoContract(SkipConstructor = true)]
internal sealed record OrderReply
{
    [ProtoMember(1)] public required int Id { get; init; }
    [ProtoMember(2)] public required string Status { get; init; }
    [ProtoMember(3)] public required decimal Total { get; init; }
}
```

Register server via `builder.Services.AddCodeFirstGrpc();` and
`app.MapGrpcService<OrderGrpcServiceImpl>();`. Note: benchmark against
`.proto`-first `Grpc.Tools` + `System.Text.Json` when cross-language teams own
contract evolution or strict Native AOT trimming is mandatory.

## Serialization Format Comparison

| Feature | `System.Text.Json` | `protobuf-net` | `MemoryPack` | `MessagePack` |
| --- | --- | --- | --- | --- |
| Wire format | Text (JSON) | Binary (protobuf) | Binary (custom) | Binary (msgpack) |
| Payload size | Larger | Very small | Very small | Small |
| Speed | Fast | Very fast | Fastest (`.NET`-only) | Very fast |
| Cross-language | Excellent | Excellent | `.NET`-only | Excellent |
| Schema evolution | Weak (additive) | Strong (field tags) | Good (`VersionTolerant`) | Moderate |
| Human readable | Yes | No | No | No |
| Native gRPC | No | Yes | No | No |
| Native AOT | First-class (`Context`) | Verify model/trim | First-class (generic) | Source-gen options |

## Checklist

- [ ] Every `[ProtoMember(N)]` and `[ProtoInclude(N, ...)]` tag is unique and permanently reserved.
- [ ] Enum value `0` is named `Unspecified` / `Unknown`.
- [ ] Immutable DTOs use `SkipConstructor = true` with `required init` properties.
- [ ] `RuntimeTypeModel` is configured once at startup (not per request).
- [ ] gRPC service methods accept `CallContext` for cancellation and deadline propagation.
- [ ] `.proto` schemas exported via `Serializer.GetProto<T>()` for polyglot consumers.
