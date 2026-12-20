# ASP.NET Core Static Gate Rules (<= .NET 10)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Stage 3 Ref | Condition Detected | Remediation |
| --- | --- | --- | --- | --- |
| `ASP001` | `ERROR` | Anti-Pattern | `UseAuthorization` called before `UseAuthentication` | Order: `UseForwardedHeaders` -> `UseExceptionHandler` -> `UseRouting` -> `UseCors` -> `UseAuthentication` -> `UseAuthorization` |
| `ASP002` | `WARN` | Best Practice | `app.MapOpenApi` present | Gate inside `if (app.Environment.IsDevelopment)` or require admin auth |
| `ASP003` | `WARN` | Best Practice | Exception message/stack leaked via `Results.Ok`/`Problem` | Return sanitized RFC 9457 `ProblemDetails` with `TraceId` only |
| `ASP004` | `WARN` | Anti-Pattern | Deprecated `KnownNetworks` (`ASPDEPR005`) | Use `KnownIPNetworks` with `System.Net.IPNetwork.Parse(...)` on `.NET 10` |
| `ASP005` | `WARN` | Best Practice | `AddMvc` / `AddControllers` surface | Confirm deliberate choice over Minimal APIs + `TypedResults` |
| `ASP006` | `ERROR` | Anti-Pattern | `UseDeveloperExceptionPage` call | Confirm strictly gated inside `app.Environment.IsDevelopment` |
| `ASP007` | `WARN` | Best Practice | `Program.cs` missing `AddProblemDetails`/`UseExceptionHandler` | Register centralized `IExceptionHandler` + `AddProblemDetails` |
| `ASP008` | `WARN` | Best Practice | Minimal API host missing `JsonSerializerContext` | Wire source-generated JSON context for Native AOT / trimming safety |
| `ASP009` | `WARN` | Best Practice | `public` concrete app class (`*Handler`, `*Middleware`, `*Endpoint`, `*Validator`, `*Service`) | Default app classes to `internal sealed` (or `file`); reserve `public` for exported APIs/contracts |

## False-Positive & Suppression Notes

- `ASP002` and `ASP006` trigger as reminders even when properly wrapped in `if (app.Environment.IsDevelopment)`; inspect surrounding 5 lines before failing PRs.
- `ASP005` is informational for established controller APIs; keep consistent styles instead of mixing controllers and Minimal APIs without reason.
- `ASP008` applies only when targeting Native AOT (`<PublishAot>true</PublishAot>`) or strict reflection-free JSON.
