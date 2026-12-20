# Architecture & SOLID Static Gate Rules (<= .NET 10)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Category | Condition Detected | Remediation |
| --- | --- | --- | --- | --- |
| `ARCH001` | `ERROR` | Best Practice | `Domain/` file imports EF Core / AspNetCore / `System.Net.Http` / `Infrastructure` | Invert dependency behind Domain/Application interface |
| `ARCH002` | `WARN` | Anti-Pattern | `Scrutor.Scan(...)` assembly scanning | Use explicit DI registrations, Keyed DI, or `Decorate<T, TDec>` |
| `ARCH003` | `WARN` | Anti-Pattern | `DispatchProxy.Create<T, TProxy>` | Replace with compile-time decorator or source generator for AOT |
| `ARCH004` | `ERROR` | Anti-Pattern | `AddSingleton<StateMachine<...>>` | Scope `Stateless` per instance/request or serialize behind a `Channel` |
| `ARCH005` | `ERROR` | Best Practice | Domain `.csproj` references Infrastructure or EF Core | Move persistence package/reference out of Domain project |

## False-Positive & Suppression Notes

- Projects intentionally adopting **Vertical Slice Architecture** (without a `Domain/` layer) will naturally skip `ARCH001` and `ARCH005`.
- Pair this fast text scan with the bundled `assets/ArchitectureTests.cs` (`TNG/ArchUnitNET`) for compiled IL-level enforcement inside `dotnet test`.
