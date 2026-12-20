# 05. Native AOT, CreateSlimBuilder, RDG & Zero-Reflection Stacks (.NET 8--10)

## Contents

- [1. `.csproj` Baseline & `CreateSlimBuilder` TLS Rule](#1-csproj-baseline--createslimbuilder-tls-rule)
- [2. Request Delegate Generator (RDG) Diagnostics (`RDG001`--`RDG013`)](#2-request-delegate-generator-rdg-diagnostics-rdg001--rdg013)
- [3. `JsonSerializerContext` Edges & `.NET 10` `PipeReader`](#3-jsonserializercontext-edges--net-10-pipereader)
- [4. `InvariantGlobalization` & `.NET 10` Pool Eviction](#4-invariantglobalization--net-10-pool-eviction)
- [5. Zero-Reflection Triad (`Immediate.Apis` + `Mediator` + `Mapperly`)](#5-zero-reflection-triad-immediateapis--mediator--mapperly)
- [6. Bad -> Good Diff & Checklist](#6-bad---good-diff--checklist)

## 1. `.csproj` Baseline & `CreateSlimBuilder` TLS Rule

Enable compile-time generators and promote trim/AOT warnings to errors so
regressions break PR CI instead of crashing production with
`MissingMetadataException`:

```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <PublishAot>true</PublishAot>
    <EnableRequestDelegateGenerator>true</EnableRequestDelegateGenerator>
    <EnableConfigurationBindingGenerator>true</EnableConfigurationBindingGenerator>
    <WarningsAsErrors>$(WarningsAsErrors);IL2026;IL3050;IL2070</WarningsAsErrors>
  </PropertyGroup>
</Project>
```

`CreateSlimBuilder` strips IIS, EventLog, regex route constraints, reflection
JSON defaults, and **HTTPS Kestrel configuration**. Terminate TLS at a verified
ingress/service mesh, or explicitly invoke
`builder.WebHost.UseKestrelHttpsConfiguration()`:

```csharp
var builder = WebApplication.CreateSlimBuilder(args);
builder.WebHost.UseKestrelHttpsConfiguration();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonContext.Default));
```

Always verify `dotnet publish -c Release -r <target-rid>` on the matching OS.

## 2. Request Delegate Generator (RDG) Diagnostics (`RDG001`--`RDG013`)

RDG replaces runtime `Expression.Compile` delegate generation with static C#
route interceptors:

| Code Range | Typical Cause | Fix |
| --- | --- | --- |
| `RDG001`--`RDG003` | Non-static/unsupported lambda or dynamic parameter type | Extract concrete `static` handler method with explicit types |
| `RDG004`--`RDG006` | Custom binder missing `BindAsync` / `IParsable<T>` | Implement static `TryParse` or `BindAsync` |
| `RDG007`--`RDG009` | Unsupported route/filter configuration or generic constraints | Simplify signature; avoid dynamic `Delegate` creation |
| `RDG010`--`RDG013` | Unsupported generic or anonymous return types (`new { ... }`) | Return named `sealed record` types registered in `JsonSerializerContext` |

## 3. `JsonSerializerContext` Edges & `.NET 10` `PipeReader`

Explicitly register root arrays, enum-keyed dictionaries, nested generic
wrappers, referenced-project DTOs, `ProblemDetails`, and
`HttpValidationProblemDetails`:

```csharp
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(Dictionary<OrderStatus, int>))]
[JsonSerializable(typeof(EnvelopeDto<OrderItemDto[]>))]
[JsonSerializable(typeof(ProblemDetails))]
[JsonSerializable(typeof(HttpValidationProblemDetails))]
internal partial class AppJsonContext : JsonSerializerContext;
```

**`.NET 10` `Json+PipeReader` trap**: Minimal APIs and MVC automatically parse
JSON through `PipeReader`. Custom `JsonConverter<T>` code that reads only
`reader.ValueSpan` breaks on multi-segment buffers -- handle
`reader.HasValueSequence`:

```csharp
internal sealed class TrimmedStringConverter : JsonConverter<string>
{
    public override string Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.HasValueSequence)
        {
            return Encoding.UTF8.GetString(reader.ValueSequence).Trim();
        }
        return (reader.GetString() ?? string.Empty).Trim();
    }

    public override void Write(
        Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
```

For OpenAPI under Native AOT, emit specs at build time with
`Microsoft.Extensions.ApiDescription.Server` rather than runtime reflection.

## 4. `InvariantGlobalization` & `.NET 10` Pool Eviction

- Enable `<InvariantGlobalization>true</InvariantGlobalization>` **only** for
  headless/internal APIs using strictly `CultureInfo.InvariantCulture`. Do NOT
  enable it if formatting localized currencies/dates or running culture-sensitive
  casing/collation (e.g., Turkish-I).
- On `.NET 10`, idle memory-pool eviction releases unused
  `MemoryPool<byte>.Shared` slabs back to the OS. Always wrap `IMemoryOwner<byte>`
  leases in `using` and verify `DOTNET_GCHeapHardLimitPercent` under burst loads.

## 5. Zero-Reflection Triad (`Immediate.Apis` + `Mediator` + `Mapperly`)

All three packages are MIT / Apache-2.0 compile-time generators with zero
runtime reflection and zero commercial licensing surprises:

- `Immediate.Apis`: compile-time Minimal API endpoint mapping and analyzers.
- `martinothamar/Mediator`: source-gen `ValueTask<T>` dispatch
  (`IsAotCompatible=true`), usable in both web and `ConsoleAOT` hosts.
- `Riok.Mapperly`: compile-time projection with
  `[Mapper(EnumMappingStrategy = EnumMappingStrategy.ByName)]` to stop silent
  enum integer drift and catch newly added sensitive entity properties.

Avoid `Scrutor.Scan`, `Carter`, `AutoMapper`, reflection `MediatR`,
`Newtonsoft.Json`, and production EF Core under `<PublishAot>true</PublishAot>`
(prefer `Dapper.AOT` or JIT hosting for EF Core-heavy apps).

## 6. Bad -> Good Diff & Checklist

```diff
- [UnconditionalSuppressMessage("Trimming", "IL2026")] // Converts build error to prod crash!
- var builder = WebApplication.CreateBuilder(args);
- builder.Services.Scan(s => s.FromAssemblyOf<Program>().AddClasses().AsImplementedInterfaces());
+ var builder = WebApplication.CreateSlimBuilder(args);
+ builder.WebHost.UseKestrelHttpsConfiguration();
+ builder.Services.ConfigureHttpJsonOptions(o =>
+     o.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonContext.Default));
+ builder.Services.AddSingleton<IOrderStore, OrderStore>();
```

- `[ ]` Target RID `dotnet publish -c Release` succeeds with zero `IL2026`/`IL3050`/`IL2070`/`RDG*` warnings.
- `[ ]` Zero `[UnconditionalSuppressMessage]` workarounds hiding trim/AOT errors.
- `[ ]` `ProblemDetails` and `HttpValidationProblemDetails` registered in `JsonSerializerContext`.
- `[ ]` Custom `JsonConverter`s handle `reader.HasValueSequence` on `.NET 10`.
- `[ ]` Published native binary smoke-tested against both `200` and `400` validation paths.
