# 05. Aspire, C# 14 & Project Hygiene Anti-Pattern Diffs (.NET 8--10)

Concrete bad -> good fixes distilled from `.NET 8 / 9 / 10` community audits
(original examples only; zero verbatim copy from unlicensed or ShareAlike
repos).

## 1. Hardcoded Localhost Ports & Unmasked Secrets in `AppHost`

```diff
- var pg = builder.AddPostgres("pg"); // Missing secret param / volume hygiene
- builder.AddProject<Projects.Api>("api")
-     .WithEnvironment("API_URL", "http://localhost:5182"); // Breaks on dynamic/isolated ports!
+ var pgPass = builder.AddParameter("pg-password", secret: true);
+ var pg = builder.AddPostgres("pg", password: pgPass).AddDatabase("ordersdb");
+ builder.AddProject<Projects.Api>("api")
+     .WithReference(pg)
+     .WaitFor(pg); // Service discovery + startup readiness!
```

## 2. Production Hosting of Dev `AppHost` vs. Target Runtime

```diff
- // Running DistributedApplication inside production Kubernetes pod as a process manager
- await DistributedApplication.CreateBuilder(args).Build().RunAsync();
+ // AppHost is for local dev / Aspire testing / manifest generation.
+ // Deploy individual service containers wired via env vars / OIDC / Managed Identity.
```

## 3. Primary-Constructor `CS9124` & Mutable `record` Aliasing

```diff
- public sealed record OrderDraft(string Id, List<string> SkuList);
- var copy = draft with { };
- copy.SkuList.Add("X"); // Mutates original draft AND breaks record equality!
+ public sealed record OrderDraft(string Id, ImmutableArray<string> SkuList);
+ var copy = draft with { SkuList = draft.SkuList.Add("X") };
```

## 4. Inline `PackageReference Version=` Bypassing CPM

```diff
  <!-- src/Orders.Api/Orders.Api.csproj (when Directory.Packages.props exists) -->
- <PackageReference Include="Serilog.AspNetCore" Version="8.0.0" />
+ <PackageReference Include="Serilog.AspNetCore" />
```

## 5. Blanket `<NoWarn>` Masking Modern Hygiene Warnings

```diff
- <NoWarn>$(NoWarn);CS9124;IL2026;IL3050;RS1036</NoWarn>
+ <WarningsAsErrors>$(WarningsAsErrors);CS9124;IL2026;IL3050;RS1036</WarningsAsErrors>
```

## 6. Long-Lived Static NuGet API Keys vs. Trusted Publishing

```diff
- env:
-   NUGET_KEY: ${{ secrets.NUGET_API_KEY }} # Static broad-scope secret
+ permissions:
+   id-token: write # Short-lived OIDC exchange scoped to protected release tag
```

## Triage Checklist

- `[ ]` Grep `localhost:[0-9]` inside `src/` service clients and `appsettings*.json`.
- `[ ]` Verify all Aspire `AddParameter` secrets specify `secret: true`.
- `[ ]` Search `PackageReference.*Version=` inside `.csproj` when `Directory.Packages.props` is present.
- `[ ]` Fail CI on `CS9124`, `IL2026`, `IL3050`, and unpinned `#:package` directives.
- `[ ]` Reject any `C# 15` / post-.NET 10 target monikers in `<= .NET 10` repositories.
