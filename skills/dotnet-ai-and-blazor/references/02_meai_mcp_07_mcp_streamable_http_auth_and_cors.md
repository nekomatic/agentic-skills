# 07. MCP Streamable HTTP: RFC 8707, `JwtBearer`, `Stateless` & Narrow CORS

## Contents

- [1. `Stateless` vs `Stateful` Session Mode](#1-stateless-vs-stateful-session-mode)
- [2. Protected MCP Server (`AddMcp` RFC 8707 + HTTPS `JwtBearer`)](#2-protected-mcp-server-addmcp-rfc-8707--https-jwtbearer)
- [3. Narrow CORS Policy for Browser Clients](#3-narrow-cors-policy-for-browser-clients)
- [4. Checklist](#4-checklist)

Upstream provenance: `modelcontextprotocol/csharp-sdk` (`main @ 09dafc9`, MIT -> Apache-2.0) `samples/AspNetCoreMcpServer/Program.cs` (L15--L37), `samples/ProtectedMcpServer/Program.cs` (L35--L114);,.

## 1. `Stateless` vs `Stateful` Session Mode

| Mode | Horizontal Scale | Server->Client Elicitation / Sampling | Default Choice |
| --- | --- | --- | --- |
| **`Stateless`** | `[+]` Affinity-free across replicas | `[-]` Not used | `[+]` **Default** for tool/resource APIs |
| **`Stateful`** | `[ ]` Requires sticky sessions | `[+]` Supported via `Mcp-Session-Id` | `[ ]` Only when server-initiated sampling is needed |

## 2. Protected MCP Server (`AddMcp` RFC 8707 + HTTPS `JwtBearer`)

Always enforce **HTTPS** resource audiences (never `http://` as in `ProtectedMcpServer/Program.cs` ), validate issuer/audience/lifetime, and call `.RequireAuthorization` + `.RequireCors(...)` on `app.MapMcp`.

```csharp
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using ModelContextProtocol.AspNetCore.Authentication;

var builder = WebApplication.CreateBuilder(args);
var resourceUri = new Uri("https://mcp.example.com/"); // HTTPS only!
var authority = "https://idp.example.com/";

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultChallengeScheme = McpAuthenticationDefaults.AuthenticationScheme;
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.Authority = authority;
        options.RequireHttpsMetadata = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidAudience = resourceUri.AbsoluteUri,
            ValidateLifetime = true
        };
    })
    .AddMcp(options =>
    {
        options.ResourceMetadata = new()
        {
            Resource = resourceUri,
            AuthorizationServers = { new Uri(authority) }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.Stateless = true)
    .WithToolsFromAssembly();
```

## 3. Narrow CORS Policy for Browser Clients

Allow only explicit trusted origins and the exact MCP headers (`Content-Type`, `MCP-Protocol-Version`, `Mcp-Session-Id`). Expose `Mcp-Session-Id` **only** when running `Stateful` mode:

```csharp
builder.Services.AddCors(options =>
{
    options.AddPolicy("McpClients", policy => policy
        .WithOrigins("https://app.example.com")
        .WithHeaders("Content-Type", "Authorization", "MCP-Protocol-Version", "Mcp-Session-Id")
        .WithMethods("GET", "POST", "DELETE")
        .WithExposedHeaders("Mcp-Session-Id"));
});
```

## 4. Checklist

- `[+]` Default to `Stateless = true` on horizontally scaled ASP.NET Core MCP services.
- `[+]` Require HTTPS `ValidAudience` and `RequireHttpsMetadata = true` with RFC 8707 `.AddMcp(...)` metadata.
- `[+]` Attach `.RequireAuthorization.RequireCors("McpClients")` to `app.MapMcp`.
- `[-]` Never use wildcard CORS (`AllowAnyOrigin`) or log JWT name/email claims verbatim.
