# 02. API Versioning & OpenAPI 3.1 (.NET 8--10)

## Contents

- [1. API Versioning with `Asp.Versioning.Http`](#1-api-versioning-with-aspversioninghttp)
- [2. Built-In OpenAPI (`Microsoft.AspNetCore.OpenApi`, .NET 9--10)](#2-built-in-openapi-microsoftaspnetcoreopenapi-net-9--10)
- [3. Build-Time OpenAPI Generation for Native AOT](#3-build-time-openapi-generation-for-native-aot)
- [4. OpenAPI Tooling Comparison](#4-openapi-tooling-comparison)
- [5. Bad -> Good Diff & Checklist](#5-bad---good-diff--checklist)

## 1. API Versioning with `Asp.Versioning.Http`

Require explicit version selection (`AssumeDefaultVersionWhenUnspecified = false`)
and advertise supported/deprecated versions via `api-supported-versions` and
`api-deprecated-versions` response headers.

```csharp
using Asp.Versioning;

builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(2, 0);
    options.AssumeDefaultVersionWhenUnspecified = false;
    options.ReportApiVersions = true;
    options.ApiVersionReader = ApiVersionReader.Combine(
        new QueryStringApiVersionReader("api-version"),
        new HeaderApiVersionReader("X-Api-Version"));
});

internal static IEndpointRouteBuilder MapCatalogVersions(this IEndpointRouteBuilder app)
{
    var versionSet = app.NewVersionedApi("Catalog");

    var v1 = versionSet.MapGroup("/api/catalog")
        .HasDeprecatedApiVersion(1, 0)
        .RequireAuthorization("CatalogRead");
    var v2 = versionSet.MapGroup("/api/catalog")
        .HasApiVersion(2, 0)
        .RequireAuthorization("CatalogRead");

    v1.MapGet("/items", ListV1Async).WithName("ListCatalogItemsV1");
    v2.MapGet("/items", ListV2Async).WithName("ListCatalogItemsV2");
    return app;
}
```

Use unique `.WithName(...)` operation IDs across versions to prevent OpenAPI
schema collisions, and keep authorization policies identical across deprecated
and current versions until sunset.

For client verification, assert both status and deprecation header:

```csharp
using var response = await client.GetAsync("/api/catalog/items?api-version=1.0", ct);
Assert.Equal(HttpStatusCode.OK, response.StatusCode);
Assert.True(response.Headers.Contains("api-deprecated-versions"));
```

## 2. Built-In OpenAPI (`Microsoft.AspNetCore.OpenApi`, .NET 9--10)

`.NET 10` defaults to OpenAPI 3.1 (`Microsoft.OpenApi` v2). Use `sealed`
DI-aware `IOpenApiDocumentTransformer` classes with primary constructors to
attach security schemes without hardcoding secrets. Always gate `MapOpenApi`
to Development or an explicit authorization policy.

```csharp
builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer<BearerSecurityTransformer>();
});

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                           // /openapi/v1.json
    app.MapOpenApi("/openapi/{documentName}.yaml"); // .NET 10 YAML endpoint
}
// Staging alternative:
// app.MapOpenApi().RequireAuthorization("InternalDocs");

internal sealed class BearerSecurityTransformer(IAuthenticationSchemeProvider schemes)
    : IOpenApiDocumentTransformer
{
    public async Task TransformAsync(
        OpenApiDocument doc,
        OpenApiDocumentTransformerContext context,
        CancellationToken ct)
    {
        if ((await schemes.GetAllSchemesAsync()).Any(s => s.Name == "Bearer"))
        {
            doc.Components ??= new OpenApiComponents();
            doc.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            doc.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                In = ParameterLocation.Header,
                BearerFormat = "JWT"
            };
        }
    }
}
```

Document endpoints accurately via `Results<...>` unions (preferred) or
`.WithName`, `.WithTags`, `.WithDescription`, and `[Description]` on DTOs and
parameters.

## 3. Build-Time OpenAPI Generation for Native AOT

For production Native AOT hosts, emit OpenAPI specs at build time with
`Microsoft.Extensions.ApiDescription.Server` so runtime carries zero generation
overhead and exposes zero anonymous schema endpoints:

```xml
<ItemGroup>
  <PackageReference Include="Microsoft.AspNetCore.OpenApi" Version="10.*" />
  <PackageReference Include="Microsoft.Extensions.ApiDescription.Server" Version="10.*" PrivateAssets="all" />
</ItemGroup>
<PropertyGroup>
  <OpenApiDocumentsDirectory>$(MSBuildProjectDirectory)/artifacts/openapi</OpenApiDocumentsDirectory>
</PropertyGroup>
```

## 4. OpenAPI Tooling Comparison

| Tool / Package | Target | AOT Friendly | Strengths & Caveats |
| --- | --- | --- | --- |
| `Microsoft.AspNetCore.OpenApi` | `.NET 9/10` | `[+]` (build-time) | Built-in, OpenAPI 3.1 on `.NET 10`, DI transformers, zero third-party dependency |
| `Swashbuckle.AspNetCore` | `.NET 8--10` | `[-]` | Mature legacy Swagger UI ecosystem; heavier reflection on schemas |
| `NSwag.AspNetCore` | `.NET 8--10` | `[-]` | Integrated C# / TypeScript client generation via `NSwag.CodeGeneration.CSharp` |
| `Scalar.AspNetCore` | `.NET 9/10` | `[+]` (Dev UI) | Modern UI paired with `MapOpenApi`; strictly gate `MapScalarApiReference` to Dev |
| Kiota CLI | Language-agnostic | N/A (build tool) | Multi-language strongly typed client generation from OpenAPI JSON/YAML |

If maintaining legacy Swashbuckle/NSwag code, gate `UseSwagger` / `UseSwaggerUI`
strictly inside `if (app.Environment.IsDevelopment())` and validate specs in CI
with schema linters (e.g., Spectral) to prevent contract drift.

## 5. Bad -> Good Diff & Checklist

```diff
- options.AssumeDefaultVersionWhenUnspecified = true; // Silent breaking upgrades!
- app.MapOpenApi(); // Leaks internal routes & schemas anonymously in production!
+ options.AssumeDefaultVersionWhenUnspecified = false;
+ options.ReportApiVersions = true;
+ if (app.Environment.IsDevelopment())
+ {
+     app.MapOpenApi();
+     app.MapOpenApi("/openapi/{documentName}.yaml");
+ }
```

- `[ ]` `AssumeDefaultVersionWhenUnspecified = false` and `ReportApiVersions = true`.
- `[ ]` Unique `.WithName(...)` operation IDs across API versions.
- `[ ]` `MapOpenApi`, Swagger UI, and Scalar UI are Development-only or authorization-gated.
- `[ ]` Native AOT services emit OpenAPI documents at build time via `ApiDescription.Server`.
