# 04 - BinarySerializer Source-Gen (`BSG001`) & Framing Bounds

Use `BinarySerializer` (MIT, `netstandard2.0;net10.0`) with
`BinarySerializer.SourceGeneration` for declarative C# binary protocols (TLV
packets, bitfields, industrial telemetry) that require Native AOT support.

## Contents

- [1. `BinarySerializer.SourceGeneration` & `BSG001`](#1-binaryserializersourcegeneration--bsg001)
- [2. The 12 Native AOT Smoke Scenarios (S1-S12)](#2-the-12-native-aot-smoke-scenarios-s1-s12)
- [3. Declarative Root DTO Pattern](#3-declarative-root-dto-pattern)
- [4. Length-Prefixed Framing & `BoundedStream`](#4-length-prefixed-framing--boundedstream)

## 1. `BinarySerializer.SourceGeneration` & `BSG001`

`TypeRegistryGenerator` checks whether `BinarySerialization.GeneratedTypeRegistry`
exists in the referenced `BinarySerializer` package. If the runtime package
predates **`10.2.0`**, it emits warning **`BSG001`** and silently skips
source-generated registration, causing runtime reflection fallback (which fails
under trimming/AOT).

```xml
<PropertyGroup>
  <TargetFramework>net10.0</TargetFramework>
  <IsAotCompatible>true</IsAotCompatible>
  <WarningsAsErrors>$(WarningsAsErrors);BSG001;IL2026;IL3050</WarningsAsErrors>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="BinarySerializer" Version="10.2.1" />
  <PackageReference Include="BinarySerializer.SourceGeneration" Version="10.2.1"
                    OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
</ItemGroup>
```

> Always pin `BinarySerializer` and `BinarySerializer.SourceGeneration` to the
> **same version >= `10.2.0`**. Annotate every root DTO with
> `[BinarySerializerRoot]` so it and its reachable graph enter the generated
> registry.

## 2. The 12 Native AOT Smoke Scenarios (S1-S12)

Test every protocol DTO suite under **both** JIT and `-p:PublishAot=true`
against golden byte arrays (`serialize == golden`, `deserialize` matches fields,
`re-serialize == golden`):

| ID | Feature Verified | Key Attribute / Mechanism |
| --- | --- | --- |
| `S1` | Properties | `[FieldOrder]` |
| `S2` | Public fields | `[FieldOrder]` |
| `S3` | Enum members | `Enum.GetValuesAsUnderlyingType` |
| `S4` | Variable `byte[]` length binding | `[FieldLength(nameof(Length))]` |
| `S5` | `List<T>` count binding | `[FieldCount(nameof(Count))]` |
| `S6` | Nested object graphs | Composed DTOs |
| `S7` | Polymorphic payload dispatch | `[Subtype(nameof(Kind), code, typeof(T))]` |
| `S8` | Immutable types | Parameterized constructor in field order |
| `S9` | Custom binding transforms | `IValueConverter` |
| `S10` | Primitive arrays + count | `[FieldCount]` on `ushort[]`/`int[]` |
| `S11` | Conditional fields via context | `[SerializeWhen]` + `RelativeSourceMode.SerializationContext` |
| `S12` | Primitive `List<byte>` | Activator / array factory |

## 3. Declarative Root DTO Pattern

```csharp
using BinarySerialization;

public enum WireKind : byte { Ping = 1, Data = 2 }

[BinarySerializerRoot]
public sealed class TelemetryFrame
{
    [FieldOrder(0)]
    public byte Version { get; set; }

    [FieldOrder(1)]
    public WireKind Kind { get; set; }

    [FieldOrder(2)]
    [FieldEndianness(Endianness.Big)]
    public ushort Length { get; set; }

    [FieldOrder(3)]
    [FieldLength(nameof(Length))]
    [Subtype(nameof(Kind), WireKind.Ping, typeof(PingBody))]
    [Subtype(nameof(Kind), WireKind.Data, typeof(DataBody))]
    public object? Body { get; set; }
}

public sealed class PingBody
{
    [FieldOrder(0)]
    [FieldEndianness(Endianness.Big)]
    public uint Nonce { get; set; }
}

public sealed class DataBody
{
    [FieldOrder(0)]
    public byte[] Bytes { get; set; } = [];
}
```

## 4. Length-Prefixed Framing & `BoundedStream`

Wire-controlled `[FieldLength]` and `[FieldCount]` bindings on untrusted streams
can trigger massive allocations if you pass a raw `NetworkStream` directly to
`Deserialize<T>(stream)`.

- Frame every message with an explicit outer length prefix validated by
  `0 <= bodyLength <= maxBodyLength` using `checked` `long` math.
- Wrap untrusted or nested sub-chunk streams with a read-only `BoundedStream`
  that tracks cumulative bytes read and throws `InvalidDataException` past
  `maxBytes` (see `06_security_dos_bounds_and_antipatterns.md`).
- Specify `[FieldEndianness(Endianness.Big)]` (or `Little`) explicitly for
  cross-platform protocols.
- Always rent temporary copy buffers from `ArrayPool<byte>.Shared` when bridging
  non-array `ReadOnlyMemory<byte>` slices to `Stream`, and return them inside
  `finally`.
